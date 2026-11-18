using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Email;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Services;

public sealed class ContractReminderServiceTests
{
    private static readonly DateTimeOffset Today = new(2026, 8, 31, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RunAsync_SelectsContractEndingInExactlyThirtyDays()
    {
        await using var scenario = await ReminderScenario.CreateAsync();
        var due = await scenario.AddContractAsync(Today.Date.AddDays(30));

        var result = await scenario.Reminders.RunAsync();

        Assert.Equal(new ContractReminderRunResult(1, 1, 0, 0), result);
        Assert.Single(scenario.Transport.Sent);
        Assert.Equal("Contract Expiry Reminder – 30 Days Remaining", scenario.Transport.Sent[0].Subject);
        Assert.Contains("Unit U-1", scenario.Transport.Sent[0].Body);
        Assert.Contains("There are 30 days remaining", scenario.Transport.Sent[0].Body);
        Assert.Contains("30 September 2026", scenario.Transport.Sent[0].Body);
        var log = await scenario.Database.Context.TenantEmailLogs.SingleAsync();
        Assert.Equal(due.Id, log.ContractId);
        Assert.True(log.Success);
    }

    [Fact]
    public async Task RunAsync_IgnoresContractsWithWrongEndDates()
    {
        await using var scenario = await ReminderScenario.CreateAsync();
        await scenario.AddContractAsync(Today.Date.AddDays(14), "14");
        await scenario.AddContractAsync(Today.Date.AddDays(16), "16");
        await scenario.AddContractAsync(Today.Date.AddDays(29), "29");
        await scenario.AddContractAsync(Today.Date.AddDays(31), "31");

        var result = await scenario.Reminders.RunAsync();

        Assert.Equal(0, result.Candidates);
        Assert.Empty(scenario.Transport.Sent);
        Assert.Empty(await scenario.Database.Context.TenantEmailLogs.ToListAsync());
    }

    [Fact]
    public async Task RunAsync_IgnoresInactiveContract()
    {
        await using var scenario = await ReminderScenario.CreateAsync();
        await scenario.AddContractAsync(Today.Date.AddDays(30), state: ContractState.Close);

        var result = await scenario.Reminders.RunAsync();

        Assert.Equal(0, result.Candidates);
        Assert.Empty(scenario.Transport.Sent);
    }

    [Fact]
    public async Task RunAsync_SkipsTenantWithoutEmail()
    {
        await using var scenario = await ReminderScenario.CreateAsync();
        await scenario.AddContractAsync(Today.Date.AddDays(30), email: string.Empty);

        var result = await scenario.Reminders.RunAsync();

        Assert.Equal(0, result.Candidates);
        Assert.Empty(scenario.Transport.Sent);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(15)]
    public async Task RunAsync_DoesNotSendDuplicateReminder(int days)
    {
        await using var scenario = await ReminderScenario.CreateAsync();
        await scenario.AddContractAsync(Today.Date.AddDays(days));

        var first = await scenario.Reminders.RunAsync();
        var second = await scenario.Reminders.RunAsync();

        Assert.Equal(1, first.Sent);
        Assert.Equal(1, second.Skipped);
        Assert.Single(scenario.Transport.Sent);
        Assert.Single(await scenario.Database.Context.TenantEmailLogs.ToListAsync());
    }

    [Fact]
    public async Task RunAsync_EmailFailureIsLoggedWithoutModifyingContract()
    {
        await using var scenario = await ReminderScenario.CreateAsync(sendSucceeds: false);
        var contract = await scenario.AddContractAsync(Today.Date.AddDays(30));
        var original = new
        {
            contract.EndDate,
            contract.ContractState,
            contract.IsSend,
            contract.SendDate,
            contract.Version
        };

        var result = await scenario.Reminders.RunAsync();
        await scenario.Database.Context.Entry(contract).ReloadAsync();

        Assert.Equal(1, result.Failed);
        Assert.Equal(original.EndDate, contract.EndDate);
        Assert.Equal(original.ContractState, contract.ContractState);
        Assert.Equal(original.IsSend, contract.IsSend);
        Assert.Equal(original.SendDate, contract.SendDate);
        Assert.Equal(original.Version, contract.Version);
        var log = await scenario.Database.Context.TenantEmailLogs.SingleAsync();
        Assert.False(log.Success);
        Assert.False(string.IsNullOrWhiteSpace(log.Error));
    }

    [Fact]
    public async Task FifteenDayReminder_HasSeparateLogAfterThirtyDayReminder()
    {
        await using var scenario = await ReminderScenario.CreateAsync();
        var contract = await scenario.AddContractAsync(Today.Date.AddDays(15));
        var emails = new TenantEmailService(scenario.Database.Context, scenario.Transport,
            new FixedTimeProvider(Today), NullLogger<TenantEmailService>.Instance);
        Assert.True((await emails.SendContractExpiryReminderAsync(contract.Id, Today.Date.AddDays(-15))).Succeeded);

        var result = await scenario.Reminders.RunAsync();
        Assert.Equal(1, result.Sent);
        Assert.Equal(2, scenario.Transport.Sent.Count);
        var message = scenario.Transport.Sent[1];
        Assert.Equal("Contract Expiry Reminder – 15 Days Remaining", message.Subject);
        Assert.Contains("There are 15 days remaining", message.Body);
        Assert.Contains("Unit U-1", message.Body);
        Assert.Contains(contract.Tenant.FirstName, message.Body);
        Assert.Contains("15 September 2026", message.Body);
        var logs = await scenario.Database.Context.TenantEmailLogs.OrderBy(log => log.Id).ToListAsync();
        Assert.Equal(new[] { TenantEmailService.ContractExpiry30DayType, TenantEmailService.ContractExpiry15DayType },
            logs.Select(log => log.Type));
        Assert.All(logs, log => Assert.True(log.Success));
        Assert.Equal(1, (await scenario.Reminders.RunAsync()).Skipped);
        Assert.Equal(2, scenario.Transport.Sent.Count);

        scenario.Database.Context.TenantEmailLogs.Add(new TenantEmailLog
        {
            ContractId = contract.Id, TenantId = contract.TenantId,
            Type = TenantEmailService.ContractExpiry15DayType, Email = contract.Tenant.Email,
            Subject = "Duplicate", Message = "Duplicate"
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => scenario.Database.Context.SaveChangesAsync());
    }

    private sealed class ReminderScenario : IAsyncDisposable
    {
        private ReminderScenario(
            SqliteTestDatabase database,
            RecordingEmailService transport,
            ContractReminderService reminders)
        {
            Database = database;
            Transport = transport;
            Reminders = reminders;
        }

        public SqliteTestDatabase Database { get; }
        public RecordingEmailService Transport { get; }
        public ContractReminderService Reminders { get; }

        public static async Task<ReminderScenario> CreateAsync(bool sendSucceeds = true)
        {
            var database = await SqliteTestDatabase.CreateAsync();
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var clock = new FixedTimeProvider(Today);
            var transport = new RecordingEmailService(sendSucceeds);
            var tenantEmails = new TenantEmailService(
                database.Context,
                transport,
                clock,
                NullLogger<TenantEmailService>.Instance);
            var reminders = new ContractReminderService(
                database.Context,
                tenantEmails,
                clock,
                NullLogger<ContractReminderService>.Instance);
            return new ReminderScenario(database, transport, reminders);
        }

        public async Task<Contract> AddContractAsync(
            DateTime endDate,
            string suffix = "1",
            ContractState state = ContractState.New,
            string? email = null)
        {
            var project = TestDataBuilder.Project($"Project {suffix}");
            Database.Context.Projects.Add(project);
            await Database.Context.SaveChangesAsync();

            var unit = TestDataBuilder.Unit(project.Id, $"U-{suffix}");
            var tenant = TestDataBuilder.Tenant(suffix);
            if (email != null)
                tenant.Email = email;
            var deposit = TestDataBuilder.Deposit();
            Database.Context.AddRange(unit, tenant, deposit);
            await Database.Context.SaveChangesAsync();

            var contract = TestDataBuilder.Contract(
                unit.Id,
                tenant.Id,
                deposit.Id,
                Today.Date.AddMonths(-11),
                endDate);
            contract.ContractState = state;
            Database.Context.Contracts.Add(contract);
            await Database.Context.SaveChangesAsync();
            return contract;
        }

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }

    private sealed class RecordingEmailService(bool succeeds) : IEmailService
    {
        public List<(string Recipient, string Subject, string Body)> Sent { get; } = [];

        public string ReadTemplate(string templatePath) => string.Empty;

        public bool Send(string recipient, string subject, string htmlBody) =>
            SendAsync(recipient, subject, htmlBody).GetAwaiter().GetResult();

        public Task<bool> SendAsync(
            string recipient,
            string subject,
            string htmlBody,
            CancellationToken cancellationToken = default)
        {
            Sent.Add((recipient, subject, htmlBody));
            return Task.FromResult(succeeds);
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
