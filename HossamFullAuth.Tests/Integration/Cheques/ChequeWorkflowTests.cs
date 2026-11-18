using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Data;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Cheques;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Cheque;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Tests.Integration.Cheques;

public sealed class ChequeWorkflowTests
{
    [Fact]
    public async Task Received_ToSentToBank_ToWithdrawn_PreservesOriginalsAndBankLink()
    {
        await using var scenario = await ChequeScenario.CreateAsync();
        var service = scenario.CreateService();

        var sent = service.SendToBank(scenario.Operation(
            scenario.WithdrawChequeId,
            scenario.WithdrawVersion,
            new DateTime(2026, 8, 5)));
        var sentCheque = await scenario.ReloadAsync(scenario.WithdrawChequeId);

        Assert.True(sent.Succeeded);
        Assert.Equal(ChequeStatus.SentToBank, sentCheque.Status);
        Assert.Equal(new DateTime(2026, 8, 5), sentCheque.DateInsideAccount);
        Assert.Equal(scenario.AccountId, sentCheque.BankAccountsId);
        Assert.Equal("WF-WITHDRAW", sentCheque.ChequeNo);
        Assert.Equal(1_250m, sentCheque.Amount);

        var withdrawn = service.MarkWithdrawn(scenario.Operation(
            sentCheque.Id,
            sentCheque.Version,
            new DateTime(2026, 8, 7)));
        var clearedCheque = await scenario.ReloadAsync(sentCheque.Id);

        Assert.True(withdrawn.Succeeded);
        Assert.Equal(ChequeStatus.Withdrawn, clearedCheque.Status);
        Assert.Equal(new DateTime(2026, 8, 7), clearedCheque.DateOfCollect);
        Assert.Equal(scenario.AccountId, clearedCheque.BankAccountsId);
        Assert.Null(clearedCheque.ReturnedDate);
        Assert.Equal(string.Empty, clearedCheque.ReturnReason);
        var summary = service.GetIndexPage(new DateTime(2026, 8, 7))
            .Summary(ChequeStatus.Withdrawn);
        Assert.Equal(1, summary.Count);
        Assert.Equal(1_250m, summary.TotalAmount);

        var invalidReturn = service.MarkReturned(new ChequeWorkflowViewModel
        {
            Id = clearedCheque.Id,
            Version = clearedCheque.Version,
            OperationDate = new DateTime(2026, 8, 8),
            BankAccountId = scenario.AccountId,
            ReturnReason = "Must not be accepted"
        });
        Assert.Equal(ChequeOperationStatus.InvalidTransition, invalidReturn.Status);
    }

    [Fact]
    public async Task Received_ToSentToBank_ToReturned_StoresDateReasonAndBankLink()
    {
        await using var scenario = await ChequeScenario.CreateAsync();
        var service = scenario.CreateService();

        Assert.True(service.SendToBank(scenario.Operation(
            scenario.ReturnChequeId,
            scenario.ReturnVersion,
            new DateTime(2026, 8, 10))).Succeeded);
        var sentCheque = await scenario.ReloadAsync(scenario.ReturnChequeId);

        var returned = service.MarkReturned(new ChequeWorkflowViewModel
        {
            Id = sentCheque.Id,
            Version = sentCheque.Version,
            OperationDate = new DateTime(2026, 8, 12),
            BankAccountId = scenario.AccountId,
            ReturnReason = "Insufficient funds"
        });
        var rejectedCheque = await scenario.ReloadAsync(sentCheque.Id);

        Assert.True(returned.Succeeded);
        Assert.Equal(ChequeStatus.Returned, rejectedCheque.Status);
        Assert.Equal(new DateTime(2026, 8, 12), rejectedCheque.ReturnedDate);
        Assert.Equal("Insufficient funds", rejectedCheque.ReturnReason);
        Assert.Equal(scenario.AccountId, rejectedCheque.BankAccountsId);
        Assert.Null(rejectedCheque.DateOfCollect);
        var summary = service.GetIndexPage(new DateTime(2026, 8, 12))
            .Summary(ChequeStatus.Returned);
        Assert.Equal(1, summary.Count);
        Assert.Equal(875m, summary.TotalAmount);

        var laterClearance = service.MarkWithdrawn(scenario.Operation(
            rejectedCheque.Id,
            rejectedCheque.Version,
            new DateTime(2026, 8, 13)));
        Assert.True(laterClearance.Succeeded, laterClearance.Error);
    }

    [Fact]
    public async Task Received_CannotSkipSentToBankOrBeSentTwice()
    {
        await using var scenario = await ChequeScenario.CreateAsync();
        var service = scenario.CreateService();

        var directWithdrawal = service.MarkWithdrawn(scenario.Operation(
            scenario.WithdrawChequeId,
            scenario.WithdrawVersion,
            new DateTime(2026, 8, 5)));
        Assert.Equal(ChequeOperationStatus.InvalidTransition, directWithdrawal.Status);

        var submission = scenario.Operation(
            scenario.WithdrawChequeId,
            scenario.WithdrawVersion,
            new DateTime(2026, 8, 5));
        Assert.True(service.SendToBank(submission).Succeeded);
        var duplicate = service.SendToBank(submission);

        Assert.Equal(ChequeOperationStatus.InvalidTransition, duplicate.Status);
        Assert.Equal(ChequeStatus.SentToBank,
            (await scenario.ReloadAsync(scenario.WithdrawChequeId)).Status);
    }

    [Fact]
    public async Task SendToBank_WithStaleVersion_ReturnsConcurrencyConflict()
    {
        await using var scenario = await ChequeScenario.CreateAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(scenario.Database.Connection)
            .Options;
        await using (var otherContext = new AppDbContext(options, new FixedCurrentUser()))
        {
            var changed = await otherContext.Cheques
                .SingleAsync(cheque => cheque.Id == scenario.WithdrawChequeId);
            changed.BankName = "Updated by another user";
            await otherContext.SaveChangesAsync();
        }
        scenario.Database.Context.ChangeTracker.Clear();

        var result = scenario.CreateService().SendToBank(scenario.Operation(
            scenario.WithdrawChequeId,
            scenario.WithdrawVersion,
            new DateTime(2026, 8, 5)));

        Assert.Equal(ChequeOperationStatus.ConcurrencyConflict, result.Status);
        Assert.Equal(ChequeStatus.Received,
            (await scenario.ReloadAsync(scenario.WithdrawChequeId)).Status);
    }

    [Fact]
    public async Task SentToBank_ChequeIdentityEdit_IsRejectedByService()
    {
        await using var scenario = await ChequeScenario.CreateAsync();
        var service = scenario.CreateService();
        Assert.True(service.SendToBank(scenario.Operation(
            scenario.WithdrawChequeId,
            scenario.WithdrawVersion,
            new DateTime(2026, 8, 5))).Succeeded);
        var sent = await scenario.ReloadAsync(scenario.WithdrawChequeId);

        var edited = service.Edit(new ViewChequeViewModel
        {
            Id = sent.Id,
            Version = sent.Version,
            BankName = "Changed Bank",
            ChequeNo = "CHANGED",
            ReceivedDate = sent.ReceivedDate,
            Amount = sent.Amount + 100m
        });
        var unchanged = await scenario.ReloadAsync(sent.Id);

        Assert.False(edited);
        Assert.Equal("WF-WITHDRAW", unchanged.ChequeNo);
        Assert.Equal("Tenant Bank", unchanged.BankName);
        Assert.Equal(1_250m, unchanged.Amount);
        Assert.Equal(ChequeStatus.SentToBank, unchanged.Status);
    }

    [Fact]
    public async Task DirectCreate_CreatesStandaloneChequeWithoutAttachingPayment()
    {
        await using var scenario = await ChequeScenario.CreateAsync();
        var service = scenario.CreateService();
        var paymentCount = await scenario.Database.Context.Payments.CountAsync();

        var chequeId = service.Create(new CreateChequeViewModel
        {
            BankName = "Standalone Bank",
            ChequeNo = "STANDALONE-1",
            ReceivedDate = new DateTime(2026, 8, 20),
            Amount = 600m
        });
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.NotNull(chequeId);
        var cheque = await scenario.Database.Context.Cheques
            .AsNoTracking()
            .SingleAsync(item => item.Id == chequeId);
        Assert.Equal(ChequeStatus.Received, cheque.Status);
        Assert.Null(cheque.BankAccountsId);
        Assert.Equal(paymentCount, await scenario.Database.Context.Payments.CountAsync());
        Assert.False(await scenario.Database.Context.Payments
            .AnyAsync(payment => payment.ChqeueId == chequeId));
    }

    private sealed class ChequeScenario : IAsyncDisposable
    {
        private ChequeScenario(
            SqliteTestDatabase database,
            int accountId,
            int withdrawChequeId,
            Guid withdrawVersion,
            int returnChequeId,
            Guid returnVersion)
        {
            Database = database;
            AccountId = accountId;
            WithdrawChequeId = withdrawChequeId;
            WithdrawVersion = withdrawVersion;
            ReturnChequeId = returnChequeId;
            ReturnVersion = returnVersion;
        }

        public SqliteTestDatabase Database { get; }
        public int AccountId { get; }
        public int WithdrawChequeId { get; }
        public Guid WithdrawVersion { get; }
        public int ReturnChequeId { get; }
        public Guid ReturnVersion { get; }

        public static async Task<ChequeScenario> CreateAsync()
        {
            var database = await SqliteTestDatabase.CreateAsync();
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Cheque Owner");
            database.Context.Owners.Add(owner);
            await database.Context.SaveChangesAsync();

            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Cheque Clearing Account",
                AccountValue = 5_000m
            });
            var withdrawCheque = Cheque("WF-WITHDRAW", 1_250m);
            var returnCheque = Cheque("WF-RETURN", 875m);
            database.Context.AddRange(account, withdrawCheque, returnCheque);
            await database.Context.SaveChangesAsync();
            database.Context.ChangeTracker.Clear();

            return new ChequeScenario(
                database,
                account.Id,
                withdrawCheque.Id,
                withdrawCheque.Version,
                returnCheque.Id,
                returnCheque.Version);
        }

        public ChequeManagerService CreateService() => new(
            Database.UnitOfWork,
            new FixedCurrentUser(),
            new BankAccountSelectionService(Database.Context));

        public ChequeWorkflowViewModel Operation(int id, Guid version, DateTime date) => new()
        {
            Id = id,
            Version = version,
            OperationDate = date,
            BankAccountId = AccountId
        };

        public async Task<Cheque> ReloadAsync(int id)
        {
            Database.Context.ChangeTracker.Clear();
            return await Database.Context.Cheques.AsNoTracking()
                .SingleAsync(cheque => cheque.Id == id);
        }

        private static Cheque Cheque(string number, decimal amount) => TestDataBuilder.Audit(new Cheque
        {
            BankName = "Tenant Bank",
            ChequeNo = number,
            ReceivedDate = new DateTime(2026, 8, 1),
            Amount = amount,
            CopyAtt = string.Empty,
            DateOfCollectAtt = string.Empty,
            BankStateAtt = string.Empty,
            ReturnReason = string.Empty
        });

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}
