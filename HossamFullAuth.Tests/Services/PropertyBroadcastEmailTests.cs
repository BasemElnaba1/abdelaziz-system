using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Email;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Services;

public sealed class PropertyBroadcastEmailTests
{
    private static readonly DateTimeOffset Today = new(2026, 9, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ActiveResident_IsPreviewedPersonalizedSentAndLogged()
    {
        await using var scenario = await BroadcastScenario.CreateAsync();
        await scenario.AddResidentAsync("1", "tenant1@example.test", "101");

        var preview = await scenario.Service.GetPropertyBroadcastPreviewAsync(scenario.Property.Id);
        var result = await scenario.Service.SendPropertyBroadcastAsync(
            scenario.Property.Id,
            "Notice for {UnitNumber}",
            "Dear {TenantName}, work at {PropertyName} for unit {UnitNumber}.");

        Assert.NotNull(preview);
        var recipient = Assert.Single(preview.Recipients);
        Assert.Equal("101", recipient.UnitNumber);
        Assert.Equal(new PropertyBroadcastResult(1, 0, 0), result);
        var delivery = Assert.Single(scenario.Transport.Attempts);
        Assert.Equal("Notice for 101", delivery.Subject);
        Assert.Contains("Dear Tenant 1", delivery.Body);
        Assert.Contains("Broadcast Property", delivery.Body);
        var log = await scenario.Database.Context.TenantEmailLogs.SingleAsync();
        Assert.Equal(TenantEmailService.PropertyBroadcastType, log.Type);
        Assert.True(log.Success);
    }

    [Fact]
    public async Task ExpiredContract_IsNotAResidentAndIsIgnored()
    {
        await using var scenario = await BroadcastScenario.CreateAsync();
        await scenario.AddResidentAsync(
            "expired",
            "expired@example.test",
            "102",
            endDate: Today.Date.AddDays(-1));

        var preview = await scenario.Service.GetPropertyBroadcastPreviewAsync(scenario.Property.Id);
        var result = await scenario.Service.SendPropertyBroadcastAsync(
            scenario.Property.Id,
            "Notice",
            "Message");

        Assert.NotNull(preview);
        Assert.Empty(preview.Recipients);
        Assert.Equal(new PropertyBroadcastResult(0, 0, 0), result);
        Assert.Empty(scenario.Transport.Attempts);
    }

    [Fact]
    public async Task DuplicateEmail_IsSentOnceAndReportedSkipped()
    {
        await using var scenario = await BroadcastScenario.CreateAsync();
        await scenario.AddResidentAsync("first", "shared@example.test", "201");
        await scenario.AddResidentAsync("second", "SHARED@example.test", "202");

        var preview = await scenario.Service.GetPropertyBroadcastPreviewAsync(scenario.Property.Id);
        var result = await scenario.Service.SendPropertyBroadcastAsync(
            scenario.Property.Id,
            "Notice",
            "Units {UnitNumber}");

        Assert.NotNull(preview);
        var recipient = Assert.Single(preview.Recipients);
        Assert.Equal("201, 202", recipient.UnitNumber);
        Assert.Equal(1, preview.Skipped);
        Assert.Equal(new PropertyBroadcastResult(1, 0, 1), result);
        Assert.Single(scenario.Transport.Attempts);
        Assert.Single(await scenario.Database.Context.TenantEmailLogs.ToListAsync());
    }

    [Fact]
    public async Task MissingEmail_IsSkipped()
    {
        await using var scenario = await BroadcastScenario.CreateAsync();
        await scenario.AddResidentAsync("missing", string.Empty, "301");

        var preview = await scenario.Service.GetPropertyBroadcastPreviewAsync(scenario.Property.Id);
        var result = await scenario.Service.SendPropertyBroadcastAsync(
            scenario.Property.Id,
            "Notice",
            "Message");

        Assert.NotNull(preview);
        Assert.Empty(preview.Recipients);
        Assert.Equal(1, preview.Skipped);
        Assert.Equal(new PropertyBroadcastResult(0, 0, 1), result);
        Assert.Empty(scenario.Transport.Attempts);
    }

    [Fact]
    public async Task PartialSmtpFailure_ContinuesAndLogsEveryRecipient()
    {
        await using var scenario = await BroadcastScenario.CreateAsync("fail@example.test");
        await scenario.AddResidentAsync("one", "one@example.test", "401");
        await scenario.AddResidentAsync("fail", "fail@example.test", "402");
        await scenario.AddResidentAsync("three", "three@example.test", "403");

        var result = await scenario.Service.SendPropertyBroadcastAsync(
            scenario.Property.Id,
            "Maintenance",
            "Dear {TenantName}");

        Assert.Equal(new PropertyBroadcastResult(2, 1, 0), result);
        Assert.Equal(3, scenario.Transport.Attempts.Count);
        var logs = await scenario.Database.Context.TenantEmailLogs
            .OrderBy(log => log.Id)
            .ToListAsync();
        Assert.Equal(3, logs.Count);
        Assert.Equal(2, logs.Count(log => log.Success));
        var failed = Assert.Single(logs.Where(log => !log.Success));
        Assert.Equal("fail@example.test", failed.Email);
        Assert.False(string.IsNullOrWhiteSpace(failed.Error));
    }

    private sealed class BroadcastScenario : IAsyncDisposable
    {
        private BroadcastScenario(
            SqliteTestDatabase database,
            Project property,
            SelectiveEmailService transport,
            TenantEmailService service)
        {
            Database = database;
            Property = property;
            Transport = transport;
            Service = service;
        }

        public SqliteTestDatabase Database { get; }
        public Project Property { get; }
        public SelectiveEmailService Transport { get; }
        public TenantEmailService Service { get; }

        public static async Task<BroadcastScenario> CreateAsync(string? failingEmail = null)
        {
            var database = await SqliteTestDatabase.CreateAsync();
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var property = TestDataBuilder.Project("Broadcast Property");
            database.Context.Projects.Add(property);
            await database.Context.SaveChangesAsync();
            var transport = new SelectiveEmailService(failingEmail);
            var service = new TenantEmailService(
                database.Context,
                transport,
                new FixedTimeProvider(Today),
                NullLogger<TenantEmailService>.Instance);
            return new BroadcastScenario(database, property, transport, service);
        }

        public async Task AddResidentAsync(
            string suffix,
            string email,
            string unitNumber,
            DateTime? endDate = null)
        {
            var tenant = TestDataBuilder.Tenant(suffix);
            tenant.Email = email;
            var unit = TestDataBuilder.Unit(Property.Id, unitNumber);
            var deposit = TestDataBuilder.Deposit();
            Database.Context.AddRange(tenant, unit, deposit);
            await Database.Context.SaveChangesAsync();

            var contract = TestDataBuilder.Contract(
                unit.Id,
                tenant.Id,
                deposit.Id,
                Today.Date.AddMonths(-1),
                endDate ?? Today.Date.AddMonths(11));
            Database.Context.Contracts.Add(contract);
            await Database.Context.SaveChangesAsync();
        }

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }

    private sealed class SelectiveEmailService(string? failingEmail) : IEmailService
    {
        public List<(string Recipient, string Subject, string Body)> Attempts { get; } = [];

        public string ReadTemplate(string templatePath) => string.Empty;

        public bool Send(string recipient, string subject, string htmlBody) =>
            SendAsync(recipient, subject, htmlBody).GetAwaiter().GetResult();

        public Task<bool> SendAsync(
            string recipient,
            string subject,
            string htmlBody,
            CancellationToken cancellationToken = default)
        {
            Attempts.Add((recipient, subject, htmlBody));
            return Task.FromResult(!string.Equals(
                recipient,
                failingEmail,
                StringComparison.OrdinalIgnoreCase));
        }

        public bool SendWithAttachments(
            string recipient,
            string subject,
            string attachmentsPath,
            string htmlBody) => Send(recipient, subject, htmlBody);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
