using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Email;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Requests;

public sealed class MaintenanceNotificationTests
{
    [Fact]
    public async Task QueueDeduplicatesRecipients_AndRollbackDiscardsJobs()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var request = await Seed(db.Context);
        // Unassigned routing keeps the existing employee/admin recipient selection.
        var role = new Microsoft.AspNetCore.Identity.IdentityRole(HossamFullAuth.Security.ApplicationRoles.Employee);
        db.Context.Roles.Add(role);
        db.Context.UserRoles.Add(new() { RoleId = role.Id, UserId = TestDataBuilder.AuditUserId });
        await db.Context.SaveChangesAsync();
        var queue = new MaintenanceNotificationQueue(db.Context);
        await using (var tx = await db.Context.Database.BeginTransactionAsync())
        {
            request = TestDataBuilder.Audit(new Request { Type = "unit", Description = "Uncommitted request", Date = DateTime.UtcNow,
                State = StateOfRequest.Unassigned, TypeOfServiceId = request.TypeOfServiceId });
            db.Context.Add(request); await db.Context.SaveChangesAsync();
            await queue.StageAsync(request, default);
            await queue.StageAsync(request, default);
            await db.Context.SaveChangesAsync();
            Assert.Single(await db.Context.MaintenanceNotifications.ToListAsync());
            await tx.RollbackAsync();
        }
        db.Context.ChangeTracker.Clear();
        Assert.Empty(await db.Context.MaintenanceNotifications.ToListAsync());
        Assert.Single(await db.Context.Requests.ToListAsync());
        request = await db.Context.Requests.SingleAsync();
        await queue.StageAsync(request, default); await db.Context.SaveChangesAsync();
        await queue.StageAsync(request, default); await db.Context.SaveChangesAsync();
        Assert.Single(await db.Context.MaintenanceNotifications.ToListAsync());
    }

    [Fact]
    public async Task FailedDeliveryRetriesAfterBackoff_WithoutResendingSuccessfulRecipients()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var clock = new Clock(); var request = await Seed(db.Context);
        var first = Job(request, clock, "first@example.test"); var second = Job(request, clock, "second@example.test");
        db.Context.AddRange(first, second); await db.Context.SaveChangesAsync();
        var calls = new List<Guid>();
        var sender = new Sender(job => {
            calls.Add(job.Id);
            return new(job.Id == second.Id && calls.Count(id => id == second.Id) == 1
                ? NotificationDeliveryOutcome.RetryableFailure : NotificationDeliveryOutcome.Delivered, "Test server refusal");
        });
        await Processor(db.Context, sender, clock).ProcessAsync(default);
        Assert.Equal(MaintenanceNotificationState.Sent, (await Read(db.Context, first.Id)).State);
        var pending = await Read(db.Context, second.Id);
        Assert.Equal(MaintenanceNotificationState.Pending, pending.State); Assert.Equal(1, pending.Attempts);
        Assert.True(pending.NextAttemptAt > clock.GetUtcNow().UtcDateTime);
        await Processor(db.Context, sender, clock).ProcessAsync(default);
        Assert.Equal(2, calls.Count);
        clock.Advance(TimeSpan.FromMinutes(1));
        await Processor(db.Context, sender, clock).ProcessAsync(default);
        await Processor(db.Context, sender, clock).ProcessAsync(default);
        Assert.Single(calls, id => id == first.Id); Assert.Equal(2, calls.Count(id => id == second.Id));
        Assert.Equal(MaintenanceNotificationState.Sent, (await Read(db.Context, second.Id)).State);
        Assert.Equal(request.Version, (await db.Context.Requests.AsNoTracking().SingleAsync()).Version);
    }

    [Fact]
    public async Task DefiniteFailuresStopAfterFiveAttempts()
    {
        await using var db = await SqliteTestDatabase.CreateAsync(); var clock = new Clock();
        var job = Job(await Seed(db.Context), clock); db.Context.Add(job); await db.Context.SaveChangesAsync();
        var sender = new Sender(_ => new(NotificationDeliveryOutcome.RetryableFailure, "Refused"));
        for (var i = 0; i < 6; i++) { await Processor(db.Context, sender, clock).ProcessAsync(default); clock.Advance(TimeSpan.FromHours(1)); }
        var saved = await Read(db.Context, job.Id);
        Assert.Equal(MaintenanceNotificationState.Failed, saved.State); Assert.Equal(5, saved.Attempts);
        Assert.Equal(5, sender.Calls); Assert.Equal("Refused", saved.LastError);
        Assert.True(await new MaintenanceNotificationQueue(db.Context).RetryFailedAsync(job.Id));
        await Processor(db.Context, new Sender(_ => new(NotificationDeliveryOutcome.Delivered)), clock).ProcessAsync(default);
        Assert.Equal(MaintenanceNotificationState.Sent, (await Read(db.Context, job.Id)).State);
        Assert.False(await new MaintenanceNotificationQueue(db.Context).RetryFailedAsync(job.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AmbiguousOrInterruptedDeliveryIsHeldInsteadOfResent(bool interrupted)
    {
        await using var db = await SqliteTestDatabase.CreateAsync(); var clock = new Clock();
        var job = Job(await Seed(db.Context), clock);
        if (interrupted) { job.State = MaintenanceNotificationState.Sending; job.Attempts = 1; job.StartedAt = clock.GetUtcNow().UtcDateTime.AddMinutes(-6); }
        db.Context.Add(job); await db.Context.SaveChangesAsync();
        var sender = new Sender(_ => new(NotificationDeliveryOutcome.UncertainFailure, "Timeout"));
        await Processor(db.Context, sender, clock).ProcessAsync(default);
        clock.Advance(TimeSpan.FromDays(1));
        await Processor(db.Context, sender, clock).ProcessAsync(default);
        Assert.False(await new MaintenanceNotificationQueue(db.Context).RetryFailedAsync(job.Id));
        Assert.Equal(interrupted ? 0 : 1, sender.Calls);
        Assert.Equal(MaintenanceNotificationState.NeedsReview, (await Read(db.Context, job.Id)).State);
    }

    [Fact]
    public async Task DeliveryAcknowledgementSaveFailureDoesNotCauseDuplicateDelivery()
    {
        await using var db = await SqliteTestDatabase.CreateAsync(); var clock = new Clock();
        var job = Job(await Seed(db.Context), clock); db.Context.Add(job); await db.Context.SaveChangesAsync();
        await db.Context.Database.ExecuteSqlRawAsync("CREATE TRIGGER FailSent BEFORE UPDATE OF State ON MaintenanceNotifications WHEN NEW.State = 2 BEGIN SELECT RAISE(ABORT, 'Injected failure'); END;");
        var sender = new Sender(_ => new(NotificationDeliveryOutcome.Delivered));
        await Assert.ThrowsAsync<SqliteException>(() => Processor(db.Context, sender, clock).ProcessAsync(default));
        clock.Advance(TimeSpan.FromMinutes(6));
        await Processor(db.Context, sender, clock).ProcessAsync(default);
        Assert.Equal(1, sender.Calls);
        Assert.Equal(MaintenanceNotificationState.NeedsReview, (await Read(db.Context, job.Id)).State);
    }

    [Fact]
    public async Task CompetingWorkersClaimOnlyOneDelivery_AndCommittedJobsSurviveRestart()
    {
        await using var source = await SqliteTestDatabase.CreateAsync(); var clock = new Clock();
        source.Context.Add(Job(await Seed(source.Context), clock)); await source.Context.SaveChangesAsync();
        var path = Path.Combine(Path.GetTempPath(), $"notification-{Guid.NewGuid():N}.db");
        try
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
            using (var target = new SqliteConnection($"Data Source={path};Pooling=False")) { target.Open(); source.Connection.BackupDatabase(target); }
            await using var first = new AppDbContext(options); await using var second = new AppDbContext(options);
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var sender = new BlockingSender(entered, release);
            var one = Processor(first, sender, clock).ProcessAsync(default);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            try { await Processor(second, sender, clock).ProcessAsync(default); }
            finally { release.TrySetResult(); }
            await one;
            Assert.Equal(1, sender.Calls);
            await Processor(second, sender, clock).ProcessAsync(default);
            Assert.Equal(1, sender.Calls);
        }
        finally { File.Delete(path); }
    }

    private static Task<MaintenanceNotification> Read(AppDbContext db, Guid id) => db.MaintenanceNotifications.AsNoTracking().SingleAsync(n => n.Id == id);
    private static MaintenanceNotificationProcessor Processor(AppDbContext db, IMaintenanceNotificationSender sender, TimeProvider clock) => new(db, sender, clock, NullLogger<MaintenanceNotificationProcessor>.Instance);
    private static MaintenanceNotification Job(Request request, Clock clock, string recipient = "supplier@example.test") => new()
    { Request = request, Recipient = recipient, Subject = "Maintenance", HtmlBody = "Repair", NextAttemptAt = clock.GetUtcNow().UtcDateTime };
    private static async Task<Request> Seed(AppDbContext db)
    {
        await TestDataBuilder.SeedAuditUserAsync(db);
        var type = TestDataBuilder.ServiceType(); db.Add(type); await db.SaveChangesAsync();
        var request = TestDataBuilder.Audit(new Request { Type = "unit", Description = "Repair needed", Date = DateTime.UtcNow,
            State = StateOfRequest.Unassigned, CoverageType = CoverageType.OwnerExtraCharge, TypeOfServiceId = type.Id });
        db.Add(request); await db.SaveChangesAsync(); return request;
    }
    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan duration) => now += duration;
    }
    private sealed class Sender(Func<MaintenanceNotification, NotificationDeliveryResult> send) : IMaintenanceNotificationSender
    {
        public int Calls { get; private set; }
        public Task<NotificationDeliveryResult> SendAsync(MaintenanceNotification notification, CancellationToken ct) { Calls++; return Task.FromResult(send(notification)); }
    }
    private sealed class BlockingSender(TaskCompletionSource entered, TaskCompletionSource release) : IMaintenanceNotificationSender
    {
        public int Calls { get; private set; }
        public async Task<NotificationDeliveryResult> SendAsync(MaintenanceNotification notification, CancellationToken ct)
        { Calls++; entered.TrySetResult(); await release.Task.WaitAsync(ct); return new(NotificationDeliveryOutcome.Delivered); }
    }
}
