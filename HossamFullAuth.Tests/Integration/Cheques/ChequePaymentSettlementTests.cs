using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Cheques;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.Payment;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Cheques;

public sealed class ChequePaymentSettlementTests
{
    [Theory]
    [InlineData(-1, true)]
    [InlineData(29, true)]
    [InlineData(30, true)]
    [InlineData(31, false)]
    public async Task ReceivedCheque_BankSubmissionEligibility_IncludesNextThirtyCalendarDays(
        int daysUntilDue,
        bool expectedEligible)
    {
        await using var scenario = await SettlementScenario.CreateRecordedAsync();
        var asOfDate = new DateTime(2026, 9, 1);
        var payment = await scenario.Database.Context.Payments
            .SingleAsync(item => item.Id == scenario.PaymentId);
        payment.Date = asOfDate.AddDays(daysUntilDue);
        await scenario.Database.Context.SaveChangesAsync();
        scenario.ClearTracking();

        var indexCheque = scenario.ChequeService.GetIndexPage(asOfDate).Cheques
            .Single(item => item.Id == scenario.ChequeId);
        var batchForm = scenario.ChequeService.GetCreateBankBatch([scenario.ChequeId], asOfDate);

        Assert.Equal(expectedEligible, indexCheque.IsReadyForBank);
        Assert.Equal(expectedEligible, batchForm is not null);
    }

    [Theory]
    [InlineData(30, ChequeOperationStatus.Succeeded)]
    [InlineData(31, ChequeOperationStatus.InvalidTransition)]
    public async Task CreateBankBatch_ValidatesThirtyDayBoundaryOnBackend(
        int daysUntilDue,
        ChequeOperationStatus expectedStatus)
    {
        await using var scenario = await SettlementScenario.CreateRecordedAsync();
        var submissionDate = new DateTime(2026, 9, 1);
        var payment = await scenario.Database.Context.Payments
            .SingleAsync(item => item.Id == scenario.PaymentId);
        payment.Date = submissionDate.AddDays(daysUntilDue);
        await scenario.Database.Context.SaveChangesAsync();
        scenario.ClearTracking();
        var cheque = await scenario.Cheque();

        var result = scenario.ChequeService.CreateBankBatch(new CreateChequeBankBatchViewModel
        {
            ChequeIds = [scenario.ChequeId],
            ChequeVersions = new Dictionary<int, Guid> { [scenario.ChequeId] = cheque.Version },
            BankAccountId = scenario.AccountId,
            SubmissionDate = submissionDate
        });

        Assert.Equal(expectedStatus, result.Status);
        scenario.ClearTracking();
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
        Assert.Empty(await scenario.Settlements());
        Assert.Equal(
            expectedStatus == ChequeOperationStatus.Succeeded
                ? ChequeStatus.SentToBank
                : ChequeStatus.Received,
            (await scenario.Cheque()).Status);
    }

    [Fact]
    public async Task NewChequePayment_RecordSubmitAndWithdraw_SettlesAndCreditsExactlyOnce()
    {
        await using var scenario = await SettlementScenario.CreateScheduledAsync();
        var originalDueDate = (await scenario.Payment()).Date;
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Equal(PaymentWorkflowGeneration.V2,
            (await scenario.Payment()).WorkflowGeneration);
        Assert.Empty(await scenario.Database.Context.Cheques.ToListAsync());
        Assert.Empty(await scenario.Settlements());

        Assert.True(scenario.RecordCheque().Succeeded);
        scenario.ClearTracking();
        var receivedPayment = await scenario.Payment();
        var receivedCheque = await scenario.Cheque();
        Assert.Equal(State.PendingPayment, receivedPayment.State);
        Assert.Equal(ChequeStatus.Received, receivedCheque.Status);
        Assert.Equal(originalDueDate, receivedPayment.Date);
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
        Assert.Empty(await scenario.Settlements());

        Assert.True(scenario.SubmitToBank().Succeeded);
        scenario.ClearTracking();
        Assert.Equal(ChequeStatus.SentToBank, (await scenario.Cheque()).Status);
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
        Assert.Empty(await scenario.Settlements());

        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = SettlementScenario.ClearanceDate;
        operation.BankAccountId = null;
        var cleared = scenario.ChequeService.MarkWithdrawn(operation);
        scenario.ClearTracking();

        Assert.True(cleared.Succeeded);
        Assert.Equal(ChequeStatus.Withdrawn, (await scenario.Cheque()).Status);
        Assert.Equal(SettlementScenario.ClearanceDate, (await scenario.Cheque()).DateOfCollect);
        Assert.Equal(State.ClearPayment, (await scenario.Payment()).State);
        Assert.Equal(PaymentWorkflowGeneration.V2,
            (await scenario.Payment()).WorkflowGeneration);
        Assert.Equal(SettlementScenario.InitialBalance + SettlementScenario.Amount,
            await scenario.AccountValue());
        var journal = Assert.Single(await scenario.Settlements());
        Assert.Equal(scenario.ChequeId, journal.ChequeId);
        Assert.Equal(scenario.PaymentId, journal.PaymentId);
        Assert.Equal(scenario.AccountId, journal.BankAccountId);
        Assert.Equal(SettlementScenario.Amount, journal.Amount);
        Assert.Equal(ChequeSettlementType.Clearance, journal.SettlementType);
        Assert.Equal(SettlementScenario.ClearanceDate, journal.SettlementDate);
        var queryResult = scenario.ChequeService.GetSettlement(scenario.ChequeId);
        Assert.NotNull(queryResult);
        Assert.Equal(journal.Id, queryResult.Id);
        Assert.Equal("Cheque Settlement Account", queryResult.BankAccountName);

        var duplicate = scenario.ChequeService.MarkWithdrawn(operation);
        scenario.ClearTracking();
        Assert.Equal(ChequeOperationStatus.InvalidTransition, duplicate.Status);
        Assert.Equal(SettlementScenario.InitialBalance + SettlementScenario.Amount,
            await scenario.AccountValue());
        Assert.Single(await scenario.Settlements());
    }

    [Fact]
    public async Task NewChequePayment_ReturnValidationAndResult_BouncesWithoutPosting()
    {
        await using var scenario = await SettlementScenario.CreateRecordedAndSubmittedAsync();
        var missingReason = scenario.Workflow(ChequeWorkflowOperation.Return);
        missingReason.OperationDate = SettlementScenario.ReturnDate;
        missingReason.ReturnReason = " ";
        Assert.Equal(ChequeOperationStatus.ValidationFailed,
            scenario.ChequeService.MarkReturned(missingReason).Status);

        var earlyDate = scenario.Workflow(ChequeWorkflowOperation.Return);
        earlyDate.OperationDate = SettlementScenario.SubmissionDate.AddDays(-1);
        earlyDate.ReturnReason = "Insufficient funds";
        Assert.Equal(ChequeOperationStatus.ValidationFailed,
            scenario.ChequeService.MarkReturned(earlyDate).Status);

        var returnedOperation = scenario.Workflow(ChequeWorkflowOperation.Return);
        returnedOperation.OperationDate = SettlementScenario.ReturnDate;
        returnedOperation.ReturnReason = "Insufficient funds";
        Assert.True(scenario.ChequeService.MarkReturned(returnedOperation).Succeeded);
        scenario.ClearTracking();

        var cheque = await scenario.Cheque();
        Assert.Equal(ChequeStatus.Returned, cheque.Status);
        Assert.Equal(SettlementScenario.ReturnDate, cheque.ReturnedDate);
        Assert.Equal("Insufficient funds", cheque.ReturnReason);
        Assert.Equal(State.BouncePayment, (await scenario.Payment()).State);
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
        Assert.Empty(await scenario.Settlements());

        Assert.Equal(ChequeOperationStatus.InvalidTransition,
            scenario.ChequeService.MarkReturned(returnedOperation).Status);
        var staleWithdraw = returnedOperation;
        staleWithdraw.Operation = ChequeWorkflowOperation.Withdraw;
        Assert.Equal(ChequeOperationStatus.ConcurrencyConflict,
            scenario.ChequeService.MarkWithdrawn(staleWithdraw).Status);
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
    }

    [Theory]
    [InlineData("Payment")]
    [InlineData("BankAccount")]
    [InlineData("ChequeSettlementJournal")]
    [InlineData("Cheque")]
    public async Task SettlementPersistenceFailure_RollsBackAllFinancialState(string table)
    {
        var failure = new FailOnTableUpdateInterceptor();
        await using var scenario = await SettlementScenario.CreateRecordedAndSubmittedAsync(failure);
        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = SettlementScenario.ClearanceDate;
        failure.Arm(table);

        Assert.Throws<TestPersistenceException>(() =>
            scenario.ChequeService.MarkWithdrawn(operation));
        scenario.ClearTracking();

        Assert.Equal(ChequeStatus.SentToBank, (await scenario.Cheque()).Status);
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
        Assert.Empty(await scenario.Settlements());
    }

    [Theory]
    [InlineData("Cheque")]
    [InlineData("Payment")]
    [InlineData("BankAccount")]
    public async Task Settlement_WithStaleFinancialVersion_FailsWithoutCredit(string entity)
    {
        await using var scenario = await SettlementScenario.CreateRecordedAndSubmittedAsync();
        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = SettlementScenario.ClearanceDate;
        await scenario.ChangeInOtherContext(entity);

        var result = scenario.ChequeService.MarkWithdrawn(operation);
        scenario.ClearTracking();

        Assert.Equal(ChequeOperationStatus.ConcurrencyConflict, result.Status);
        Assert.Equal(ChequeStatus.SentToBank, (await scenario.Cheque()).Status);
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        var expectedBalance = entity == "BankAccount"
            ? SettlementScenario.InitialBalance + 5
            : SettlementScenario.InitialBalance;
        Assert.Equal(expectedBalance, await scenario.AccountValue());
    }

    [Fact]
    public async Task LegacyClearPayment_SentCheque_IsNotCreditedAgain()
    {
        await using var scenario = await SettlementScenario.CreateRecordedAndSubmittedAsync(
            workflowGeneration: null);
        var payment = await scenario.Database.Context.Payments.SingleAsync(p => p.Id == scenario.PaymentId);
        payment.State = State.ClearPayment;
        await scenario.Database.Context.SaveChangesAsync();
        scenario.ClearTracking();
        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = SettlementScenario.ClearanceDate;

        var result = scenario.ChequeService.MarkWithdrawn(operation);
        scenario.ClearTracking();

        Assert.Equal(ChequeOperationStatus.ValidationFailed, result.Status);
        Assert.Contains("historical reconciliation", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ChequeStatus.SentToBank, (await scenario.Cheque()).Status);
        Assert.Null((await scenario.Payment()).WorkflowGeneration);
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
        Assert.Empty(await scenario.Settlements());
    }

    [Fact]
    public async Task LegacyClearWithdrawnCheque_IsNotBackfilledOrPostedAgain()
    {
        await using var scenario = await SettlementScenario.CreateRecordedAndSubmittedAsync(
            workflowGeneration: null);
        var payment = await scenario.Database.Context.Payments
            .SingleAsync(item => item.Id == scenario.PaymentId);
        var cheque = await scenario.Database.Context.Cheques
            .SingleAsync(item => item.Id == scenario.ChequeId);
        payment.State = State.ClearPayment;
        cheque.Status = ChequeStatus.Withdrawn;
        cheque.DateOfCollect = SettlementScenario.ClearanceDate;
        await scenario.Database.Context.SaveChangesAsync();
        scenario.ClearTracking();

        Assert.Null(scenario.ChequeService.GetSettlement(scenario.ChequeId));
        Assert.Null((await scenario.Payment()).WorkflowGeneration);
        Assert.Empty(await scenario.Settlements());
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());

        Assert.Null(scenario.ChequeService.GetWorkflow(
            scenario.ChequeId, ChequeWorkflowOperation.Withdraw, DateTime.Today));
        scenario.ClearTracking();
        Assert.Empty(await scenario.Settlements());
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
    }

    [Fact]
    public async Task LegacyPendingPlaceholder_IsNotSilentlyReinterpreted()
    {
        await using var scenario = await SettlementScenario.CreateLegacyPendingAsync();
        Assert.True(scenario.SubmitToBank().Succeeded);
        scenario.ClearTracking();
        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = SettlementScenario.ClearanceDate;

        var result = scenario.ChequeService.MarkWithdrawn(operation);
        scenario.ClearTracking();

        Assert.Equal(ChequeOperationStatus.ValidationFailed, result.Status);
        Assert.Contains("historical reconciliation", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ChequeStatus.SentToBank, (await scenario.Cheque()).Status);
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Null((await scenario.Payment()).WorkflowGeneration);
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
        Assert.Empty(await scenario.Settlements());
    }

    [Fact]
    public async Task EditingLegacyAuditEvidence_DoesNotEnableAutomaticSettlement()
    {
        await using var scenario = await SettlementScenario.CreateRecordedAndSubmittedAsync(
            workflowGeneration: null);
        var payment = await scenario.Database.Context.Payments
            .SingleAsync(item => item.Id == scenario.PaymentId);
        payment.Notes = "edited after cheque receipt";
        payment.UpdatedDate = DateTime.Now.AddYears(10);
        payment.UpdatedByUser = TestDataBuilder.AuditUserId;
        await scenario.Database.Context.SaveChangesAsync();
        scenario.ClearTracking();
        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = SettlementScenario.ClearanceDate;

        var result = scenario.ChequeService.MarkWithdrawn(operation);
        scenario.ClearTracking();

        Assert.Equal(ChequeOperationStatus.ValidationFailed, result.Status);
        Assert.Contains("legacy or unknown-workflow", result.Error,
            StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ChequeStatus.SentToBank, (await scenario.Cheque()).Status);
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Null((await scenario.Payment()).WorkflowGeneration);
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
        Assert.Empty(await scenario.Settlements());
    }

    [Theory]
    [InlineData("MultiplePayments")]
    [InlineData("PaymentAndDeposit")]
    public async Task AmbiguousFinancialOwnership_IsRejectedAtOwnershipAssignment(string ambiguity)
    {
        await using var scenario = await SettlementScenario.CreateRecordedAndSubmittedAsync();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.AddAmbiguousSource(ambiguity));
        scenario.ClearTracking();

        Assert.Contains("at most one active financial owner", error.Message,
            StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ChequeStatus.SentToBank, (await scenario.Cheque()).Status);
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
        Assert.Empty(await scenario.Settlements());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StandaloneOrDepositCheque_ResultDoesNotCreatePaymentOrPost(bool depositLinked)
    {
        await using var scenario = await SettlementScenario.CreateStandaloneAsync(depositLinked);
        Assert.True(scenario.SubmitToBank().Succeeded);
        scenario.ClearTracking();
        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = SettlementScenario.ClearanceDate;

        Assert.True(scenario.ChequeService.MarkWithdrawn(operation).Succeeded);
        scenario.ClearTracking();

        Assert.Equal(ChequeStatus.Withdrawn, (await scenario.Cheque()).Status);
        Assert.Empty(await scenario.Database.Context.Payments.ToListAsync());
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
        Assert.Equal(depositLinked ? 1 : 0,
            await scenario.Database.Context.Deposits.CountAsync(deposit => deposit.ChequeId == scenario.ChequeId));
        Assert.Empty(await scenario.Settlements());
    }

    [Fact]
    public async Task ChequePaymentAmountMismatch_IsRejectedWithoutSettlement()
    {
        await using var scenario = await SettlementScenario.CreateRecordedAsync();
        var mismatchedCheque = await scenario.Database.Context.Cheques
            .SingleAsync(item => item.Id == scenario.ChequeId);
        mismatchedCheque.Amount = SettlementScenario.Amount + 100;
        await scenario.Database.Context.SaveChangesAsync();
        scenario.ClearTracking();
        Assert.True(scenario.SubmitToBank().Succeeded);
        scenario.ClearTracking();
        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = SettlementScenario.ClearanceDate;

        var result = scenario.ChequeService.MarkWithdrawn(operation);
        scenario.ClearTracking();

        Assert.Equal(ChequeOperationStatus.ValidationFailed, result.Status);
        Assert.Contains("amount does not match", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ChequeStatus.SentToBank, (await scenario.Cheque()).Status);
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Equal(SettlementScenario.InitialBalance, await scenario.AccountValue());
        Assert.Empty(await scenario.Settlements());
    }

    [Fact]
    public async Task PaymentLevelBounce_RejectsChequePayment()
    {
        await using var scenario = await SettlementScenario.CreateRecordedAsync();

        var result = scenario.PaymentManager().BouncePayment(
            scenario.PaymentId, "manual bounce", false, string.Empty, string.Empty);
        scenario.ClearTracking();

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors,
            error => error.Message.Contains("linked cheque", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Equal(ChequeStatus.Received, (await scenario.Cheque()).Status);
        Assert.Empty(await scenario.Settlements());
    }

    [Fact]
    public async Task DatabaseUniqueness_BlocksDuplicateSettlementRow()
    {
        await using var scenario = await SettlementScenario.CreateRecordedAndSubmittedAsync();
        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = SettlementScenario.ClearanceDate;
        Assert.True(scenario.ChequeService.MarkWithdrawn(operation).Succeeded);
        scenario.ClearTracking();

        scenario.Database.Context.ChequeSettlementJournals.Add(
            TestDataBuilder.Audit(new ChequeSettlementJournal
            {
                ChequeId = scenario.ChequeId,
                PaymentId = scenario.PaymentId,
                BankAccountId = scenario.AccountId,
                Amount = SettlementScenario.Amount,
                SettlementType = ChequeSettlementType.Clearance,
                SettlementDate = SettlementScenario.ClearanceDate
            }));

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            scenario.Database.Context.SaveChangesAsync());
        scenario.ClearTracking();
        Assert.Single(await scenario.Settlements());
        Assert.Equal(SettlementScenario.InitialBalance + SettlementScenario.Amount,
            await scenario.AccountValue());
    }

    [Fact]
    public async Task SettlementJournal_IsAppendOnly()
    {
        await using var scenario = await SettlementScenario.CreateRecordedAndSubmittedAsync();
        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = SettlementScenario.ClearanceDate;
        Assert.True(scenario.ChequeService.MarkWithdrawn(operation).Succeeded);
        scenario.ClearTracking();

        var journal = await scenario.Database.Context.ChequeSettlementJournals.SingleAsync();
        journal.Amount++;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Database.Context.SaveChangesAsync());
        scenario.ClearTracking();

        journal = await scenario.Database.Context.ChequeSettlementJournals.SingleAsync();
        scenario.Database.Context.Remove(journal);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Database.Context.SaveChangesAsync());
        scenario.ClearTracking();

        var persisted = Assert.Single(await scenario.Settlements());
        Assert.Equal(SettlementScenario.Amount, persisted.Amount);
    }

    [Theory]
    [InlineData("Cheque")]
    [InlineData("Payment")]
    [InlineData("BankAccount")]
    public async Task SettlementJournal_PreventsPrincipalCascadeDelete(string principal)
    {
        await using var scenario = await SettlementScenario.CreateRecordedAndSubmittedAsync();
        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = SettlementScenario.ClearanceDate;
        Assert.True(scenario.ChequeService.MarkWithdrawn(operation).Succeeded);
        scenario.ClearTracking();

        object entity = principal switch
        {
            "Cheque" => await scenario.Database.Context.Cheques
                .SingleAsync(item => item.Id == scenario.ChequeId),
            "Payment" => await scenario.Database.Context.Payments
                .SingleAsync(item => item.Id == scenario.PaymentId),
            "BankAccount" => await scenario.Database.Context.BankAccounts
                .SingleAsync(item => item.Id == scenario.AccountId),
            _ => throw new ArgumentOutOfRangeException(nameof(principal))
        };
        scenario.Database.Context.Remove(entity);

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            scenario.Database.Context.SaveChangesAsync());
        scenario.ClearTracking();
        Assert.Single(await scenario.Settlements());
    }

    [Fact]
    public async Task ConcurrentDuplicateClearance_CommitsOneCreditAndOneJournal()
    {
        await using var scenario = await SettlementScenario.CreateRecordedAndSubmittedAsync();
        var databasePath = Path.Combine(
            Path.GetTempPath(), $"cheque-settlement-{Guid.NewGuid():N}.db");
        try
        {
            await using (var destination = new SqliteConnection($"Data Source={databasePath}"))
            {
                await destination.OpenAsync();
                scenario.Database.Connection.BackupDatabase(destination);
            }

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite($"Data Source={databasePath};Foreign Keys=True;Default Timeout=10")
                .Options;
            await using var contextA = new AppDbContext(options, new FixedCurrentUser());
            await using var contextB = new AppDbContext(options, new FixedCurrentUser());
            var serviceA = CreateChequeService(contextA);
            var serviceB = CreateChequeService(contextB);
            var requestA = serviceA.GetWorkflow(
                scenario.ChequeId, ChequeWorkflowOperation.Withdraw, DateTime.Today)!;
            var requestB = serviceB.GetWorkflow(
                scenario.ChequeId, ChequeWorkflowOperation.Withdraw, DateTime.Today)!;
            requestA.OperationDate = SettlementScenario.ClearanceDate;
            requestB.OperationDate = SettlementScenario.ClearanceDate;

            var results = await Task.WhenAll(
                Task.Run(() => serviceA.MarkWithdrawn(requestA)),
                Task.Run(() => serviceB.MarkWithdrawn(requestB)));

            Assert.Single(results, result => result.Succeeded);
            await using var verification = new AppDbContext(options, new FixedCurrentUser());
            Assert.Single(await verification.ChequeSettlementJournals.AsNoTracking().ToListAsync());
            Assert.Equal(SettlementScenario.InitialBalance + SettlementScenario.Amount,
                (await verification.BankAccounts.AsNoTracking()
                    .SingleAsync(item => item.Id == scenario.AccountId)).AccountValue);
        }
        finally
        {
            if (File.Exists(databasePath)) File.Delete(databasePath);
        }
    }

    private static ChequeManagerService CreateChequeService(AppDbContext context) => new(
        new UnitOfWork(context),
        new FixedCurrentUser(),
        new BankAccountSelectionService(context));

    private sealed class SettlementScenario : IAsyncDisposable
    {
        public const decimal InitialBalance = 10_000;
        public const decimal Amount = 1_000;
        public static readonly DateTime DueDate = new(2026, 8, 15);
        public static readonly DateTime ReceivedDate = new(2026, 8, 20);
        public static readonly DateTime SubmissionDate = new(2026, 8, 22);
        public static readonly DateTime ClearanceDate = new(2026, 8, 24);
        public static readonly DateTime ReturnDate = new(2026, 8, 25);

        private SettlementScenario(
            SqliteTestDatabase database,
            int accountId,
            int contractId,
            int paymentId,
            Guid paymentVersion,
            int chequeId = 0)
        {
            Database = database;
            AccountId = accountId;
            ContractId = contractId;
            PaymentId = paymentId;
            PaymentVersion = paymentVersion;
            ChequeId = chequeId;
            ChequeService = new ChequeManagerService(
                Database.UnitOfWork,
                new FixedCurrentUser(),
                new BankAccountSelectionService(Database.Context));
        }

        public SqliteTestDatabase Database { get; }
        public int AccountId { get; }
        public int ContractId { get; }
        public int PaymentId { get; }
        public Guid PaymentVersion { get; private set; }
        public int ChequeId { get; private set; }
        public ChequeManagerService ChequeService { get; }

        public static async Task<SettlementScenario> CreateScheduledAsync(
            IInterceptor? interceptor = null,
            PaymentWorkflowGeneration? workflowGeneration = PaymentWorkflowGeneration.V2)
        {
            var database = await SqliteTestDatabase.CreateAsync(
                interceptor == null ? null : [interceptor]);
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Settlement Owner");
            database.Context.Owners.Add(owner);
            await database.Context.SaveChangesAsync();
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Cheque Settlement Account",
                AccountValue = InitialBalance
            });
            database.Context.BankAccounts.Add(account);
            await database.Context.SaveChangesAsync();
            var project = TestDataBuilder.Project("Settlement Project");
            project.OwnerId = owner.Id;
            project.BankAccountsId = account.Id;
            var tenant = TestDataBuilder.Tenant("settlement");
            var deposit = TestDataBuilder.Deposit();
            database.Context.AddRange(project, tenant, deposit);
            await database.Context.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id, "SET-1", UnitState.Occupied);
            database.Context.Units.Add(unit);
            await database.Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(
                unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 8, 1), new DateTime(2027, 7, 31));
            contract.TypeOfPayment = TypeOfPayment.Cheque;
            database.Context.Contracts.Add(contract);
            await database.Context.SaveChangesAsync();
            var payment = TestDataBuilder.Payment(
                contract.Id, Amount, DueDate, State.PendingPayment);
            payment.WorkflowGeneration = workflowGeneration;
            payment.TypeOfPayment = TypeOfPayment.Cheque;
            payment.Cash = null!;
            payment.CashId = null;
            database.Context.Payments.Add(payment);
            await database.Context.SaveChangesAsync();
            database.Context.ChangeTracker.Clear();
            return new SettlementScenario(
                database, account.Id, contract.Id, payment.Id, payment.Version);
        }

        public static async Task<SettlementScenario> CreateRecordedAsync(
            IInterceptor? interceptor = null,
            decimal chequeAmount = Amount,
            PaymentWorkflowGeneration? workflowGeneration = PaymentWorkflowGeneration.V2)
        {
            var scenario = await CreateScheduledAsync(interceptor, workflowGeneration);
            Assert.True(scenario.RecordCheque(chequeAmount).Succeeded);
            scenario.ClearTracking();
            return scenario;
        }

        public static async Task<SettlementScenario> CreateRecordedAndSubmittedAsync(
            IInterceptor? interceptor = null,
            decimal chequeAmount = Amount,
            PaymentWorkflowGeneration? workflowGeneration = PaymentWorkflowGeneration.V2)
        {
            var scenario = await CreateRecordedAsync(
                interceptor, chequeAmount, workflowGeneration);
            Assert.True(scenario.SubmitToBank().Succeeded);
            scenario.ClearTracking();
            return scenario;
        }

        public static async Task<SettlementScenario> CreateLegacyPendingAsync()
        {
            var scenario = await CreateScheduledAsync(workflowGeneration: null);
            var payment = await scenario.Database.Context.Payments
                .SingleAsync(item => item.Id == scenario.PaymentId);
            var cheque = TestDataBuilder.Audit(new Cheque
            {
                Amount = Amount,
                ReceivedDate = ReceivedDate,
                BankName = "Legacy Bank",
                ChequeNo = "LEGACY-PENDING",
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                BankStateAtt = string.Empty,
                Status = ChequeStatus.Received
            });
            payment.Chqeue = cheque;
            await scenario.Database.Context.SaveChangesAsync();
            await scenario.Database.Context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Payment SET UpdatedDate = NULL WHERE Id = {payment.Id}");
            scenario.ChequeId = cheque.Id;
            scenario.PaymentVersion = payment.Version;
            scenario.ClearTracking();
            return scenario;
        }

        public static async Task<SettlementScenario> CreateStandaloneAsync(bool depositLinked)
        {
            var scenario = await CreateScheduledAsync();
            var scheduled = await scenario.Database.Context.Payments
                .SingleAsync(item => item.Id == scenario.PaymentId);
            scenario.Database.Context.Payments.Remove(scheduled);
            var cheque = TestDataBuilder.Audit(new Cheque
            {
                Amount = Amount,
                ReceivedDate = ReceivedDate,
                BankName = "Standalone Bank",
                ChequeNo = depositLinked ? "DEPOSIT-ONLY" : "STANDALONE",
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                BankStateAtt = string.Empty,
                Status = ChequeStatus.Received
            });
            scenario.Database.Context.Cheques.Add(cheque);
            if (depositLinked)
            {
                var deposit = TestDataBuilder.Audit(new Deposit
                {
                    DepositType = DepositType.Cheque,
                    Cheque = cheque
                });
                scenario.Database.Context.Deposits.Add(deposit);
            }
            await scenario.Database.Context.SaveChangesAsync();
            scenario.ChequeId = cheque.Id;
            scenario.ClearTracking();
            return scenario;
        }

        public PaymentOperationResult RecordCheque(decimal chequeAmount = Amount)
        {
            var result = PaymentRecordingService().Record(new ViewPaymentViewModel
            {
                Id = PaymentId,
                Version = PaymentVersion,
                Amount = Amount,
                TypeOfPayment = TypeOfPayment.Cheque,
                Chqeue = new ViewChequeViewModel
                {
                    Amount = chequeAmount,
                    ReceivedDate = ReceivedDate,
                    BankName = "Issuing Bank",
                    ChequeNo = "PHASE2C-001"
                }
            });
            if (result.Succeeded)
            {
                ClearTracking();
                var payment = Database.Context.Payments.AsNoTracking()
                    .Single(item => item.Id == PaymentId);
                PaymentVersion = payment.Version;
                ChequeId = payment.ChqeueId!.Value;
            }
            return result;
        }

        public ChequeBankBatchOperationResult SubmitToBank()
        {
            ClearTracking();
            var cheque = Database.Context.Cheques.AsNoTracking()
                .Single(item => item.Id == ChequeId);
            return ChequeService.CreateBankBatch(new CreateChequeBankBatchViewModel
            {
                ChequeIds = [ChequeId],
                ChequeVersions = new Dictionary<int, Guid> { [ChequeId] = cheque.Version },
                BankAccountId = AccountId,
                SubmissionDate = SubmissionDate
            });
        }

        public ChequeWorkflowViewModel Workflow(ChequeWorkflowOperation operation)
        {
            ClearTracking();
            return ChequeService.GetWorkflow(ChequeId, operation, DateTime.Today)!;
        }

        public PaymentRecordingService PaymentRecordingService() => new(
            Database.UnitOfWork,
            new FakeFileStorageService(),
            new FixedCurrentUser(),
            NullLogger<PaymentRecordingService>.Instance);

        public PaymentManagerService PaymentManager() => new(
            Database.UnitOfWork,
            new FakeFileStorageService(),
            NullLogger<PaymentManagerService>.Instance,
            new FixedCurrentUser(),
            new FakeEmailService(),
            PaymentRecordingService());

        public Task<Payment> Payment() => Database.Context.Payments.AsNoTracking()
            .SingleAsync(item => item.Id == PaymentId);

        public Task<Cheque> Cheque() => Database.Context.Cheques.AsNoTracking()
            .SingleAsync(item => item.Id == ChequeId);

        public async Task<decimal> AccountValue() => (await Database.Context.BankAccounts
            .AsNoTracking().SingleAsync(item => item.Id == AccountId)).AccountValue;

        public Task<List<ChequeSettlementJournal>> Settlements() =>
            Database.Context.ChequeSettlementJournals.AsNoTracking()
                .Where(item => item.ChequeId == ChequeId)
                .ToListAsync();

        public async Task ChangeInOtherContext(string entity)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(Database.Connection)
                .Options;
            await using var context = new AppDbContext(options, new FixedCurrentUser());
            switch (entity)
            {
                case "Cheque":
                    (await context.Cheques.SingleAsync(item => item.Id == ChequeId)).BankName += " changed";
                    break;
                case "Payment":
                    (await context.Payments.SingleAsync(item => item.Id == PaymentId)).Notes = "changed";
                    break;
                case "BankAccount":
                    // Post-ledger, tracked AccountValue writes without a ledger
                    // transaction are rejected. Simulate an external concurrent
                    // writer (raw SQL) that moves the balance and version token.
                    await context.Database.ExecuteSqlRawAsync(
                        "UPDATE BankAccount SET AccountValue = AccountValue + 5, Version = {0} WHERE Id = {1}",
                        Guid.NewGuid().ToString().ToUpperInvariant(), AccountId);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(entity));
            }
            await context.SaveChangesAsync();
        }

        public async Task AddAmbiguousSource(string ambiguity)
        {
            var cheque = await Database.Context.Cheques.SingleAsync(item => item.Id == ChequeId);
            switch (ambiguity)
            {
                case "MultiplePayments":
                    var duplicate = TestDataBuilder.Payment(
                        ContractId, Amount, DueDate.AddMonths(1), State.PendingPayment);
                    duplicate.TypeOfPayment = TypeOfPayment.Cheque;
                    duplicate.Cash = null!;
                    duplicate.ChqeueId = cheque.Id;
                    duplicate.Chqeue = cheque;
                    duplicate.UpdatedDate = DateTime.Now;
                    Database.Context.Payments.Add(duplicate);
                    break;
                case "PaymentAndDeposit":
                    Database.Context.Deposits.Add(TestDataBuilder.Audit(new Deposit
                    {
                        DepositType = DepositType.Cheque,
                        ChequeId = cheque.Id,
                        Cheque = cheque
                    }));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(ambiguity));
            }
            await Database.Context.SaveChangesAsync();
        }

        public void ClearTracking() => Database.Context.ChangeTracker.Clear();

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }

    private sealed class FailOnTableUpdateInterceptor : SaveChangesInterceptor
    {
        private string? _table;

        public void Arm(string table) => _table = table;

        private void FailIfArmed(DbContext? context)
        {
            if (_table != null
                && context?.ChangeTracker.Entries().Any(entry =>
                    entry.State is EntityState.Added or EntityState.Modified
                    && entry.Metadata.GetTableName() == _table) == true)
            {
                var table = _table;
                _table = null;
                throw new TestPersistenceException($"Forced {table} update failure.");
            }
        }

        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            FailIfArmed(eventData.Context);
            return result;
        }
    }
}
