using System.Data.Common;
using System.Net;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.FinancialReconciliation;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Tests.Integration.FinancialReconciliation;

public sealed class FinancialReconciliationWorkspaceTests
{
    [Theory]
    [InlineData(null, null, HttpStatusCode.Unauthorized)]
    [InlineData("owner-reconciliation", ApplicationRoles.Owner, HttpStatusCode.Forbidden)]
    [InlineData("employee-reconciliation", ApplicationRoles.Employee, HttpStatusCode.Forbidden)]
    [InlineData("admin-reconciliation", ApplicationRoles.Admin, HttpStatusCode.OK)]
    public async Task Index_IsRestrictedToAdministrators(
        string? userId,
        string? role,
        HttpStatusCode expected)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = userId == null
            ? factory.CreateUnauthenticatedClient()
            : factory.CreateAuthenticatedClient(userId, role!);

        var response = await client.GetAsync("/FinancialReconciliation");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Navigation_IsVisibleOnlyToAdmin()
    {
        using var factory = new CustomWebApplicationFactory();
        using var admin = factory.CreateAuthenticatedClient("admin-reconciliation-nav", ApplicationRoles.Admin);
        using var employee = factory.CreateAuthenticatedClient("employee-reconciliation-nav", ApplicationRoles.Employee);

        var adminHtml = await admin.GetStringAsync("/Dashboard");
        var employeeHtml = await employee.GetStringAsync("/Dashboard");

        Assert.Contains("Financial Reconciliation", adminHtml);
        Assert.DoesNotContain("Financial Reconciliation", employeeHtml);
    }

    [Theory]
    [InlineData(null, null, HttpStatusCode.Unauthorized)]
    [InlineData("owner-reconciliation-details", ApplicationRoles.Owner, HttpStatusCode.Forbidden)]
    [InlineData("employee-reconciliation-details", ApplicationRoles.Employee, HttpStatusCode.Forbidden)]
    public async Task Details_DeniesUnauthorizedRoles(string? userId, string? role, HttpStatusCode expected)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = userId == null
            ? factory.CreateUnauthenticatedClient()
            : factory.CreateAuthenticatedClient(userId, role!);

        var response = await client.GetAsync("/FinancialReconciliation/Details/1");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Index_UsesEvaluatorStatus_AndCoversLegacyAndV2Scenarios()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var service = Service(database.Context);

        var model = await service.GetIndexAsync(new FinancialReconciliationQuery(), "Admin");
        var ids = model.Records.Select(item => item.PaymentId).ToHashSet();

        Assert.DoesNotContain(scenario.ValidCashId, ids);
        Assert.DoesNotContain(scenario.OutstandingCashId, ids);
        Assert.DoesNotContain(scenario.AwaitingChequeId, ids);
        Assert.DoesNotContain(scenario.ReturnedChequeId, ids);
        Assert.DoesNotContain(scenario.ValidClearanceId, ids);
        Assert.Contains(scenario.LegacyClearReceivedId, ids);
        Assert.Contains(scenario.LegacyClearSentId, ids);
        Assert.Contains(scenario.LegacyClearWithdrawnId, ids);
        Assert.Contains(scenario.LegacyBounceReceivedId, ids);
        Assert.Contains(scenario.LegacyPendingReceivedId, ids);
        Assert.Contains(scenario.V2MissingJournalId, ids);
        Assert.Contains(scenario.V2AmountMismatchId, ids);
        Assert.Contains(scenario.V2JournalAmountMismatchId, ids);
        Assert.Contains(scenario.V2AccountMismatchId, ids);
        Assert.Contains(scenario.V2StateConflictId, ids);

        Assert.Equal(model.Records.Count, model.Summary.RecordsRequiringReview);
        Assert.Equal(model.Records.Sum(item => item.Amount), model.Summary.AmountRequiringReview);
        Assert.All(model.Records, item => Assert.Equal("Requires Review", item.EvaluatorStatus));
        Assert.Contains(model.Records, item => item.ReviewGroup == ReconciliationReviewGroup.HistoricalReview);
        Assert.Contains(model.Records, item => item.ReviewGroup == ReconciliationReviewGroup.CurrentWorkflowIntegrityReview);
    }

    [Fact]
    public async Task Details_ShowsEvidenceConservatively_AndReadsDoNotMutateData()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var before = await SnapshotAsync(database.Context);
        database.Context.ChangeTracker.Clear();
        var service = Service(database.Context);

        var legacy = await service.GetDetailsAsync(scenario.LegacyClearSentId, "Admin");
        var v2 = await service.GetDetailsAsync(scenario.V2MissingJournalId, "Admin");
        var ownership = await service.GetDetailsAsync(scenario.V2OwnershipConflictId, "Admin");
        var journalMismatch = await service.GetDetailsAsync(scenario.V2JournalAmountMismatchId, "Admin");
        var accountMismatch = await service.GetDetailsAsync(scenario.V2AccountMismatchId, "Admin");

        Assert.NotNull(legacy);
        Assert.NotNull(legacy!.Cheque);
        Assert.Equal("Requires Review", legacy.EvaluatorStatus);
        Assert.Equal(ReconciliationReviewGroup.HistoricalReview, legacy.ReviewGroup);
        Assert.Contains("absence of a journal does not prove", legacy.SettlementEvidenceMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Historical posting cannot be determined automatically", legacy.SettlementEvidenceMessage);
        Assert.DoesNotContain("Money was never posted", legacy.SettlementEvidenceMessage, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(legacy.BankAccounts);
        Assert.Contains("contextual only", legacy.BankAccountContextNotice, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrWhiteSpace(legacy.RecommendedNextStep));

        Assert.NotNull(v2);
        Assert.Equal(ReconciliationReviewGroup.CurrentWorkflowIntegrityReview, v2!.ReviewGroup);
        Assert.Contains("Expected settlement evidence is missing", v2.SettlementEvidenceMessage);
        Assert.Contains("system integrity", v2.SettlementEvidenceMessage, StringComparison.OrdinalIgnoreCase);

        Assert.NotNull(ownership);
        Assert.True(ownership!.Ownership.HasIntegrityWarning);
        Assert.Equal(1, ownership.Ownership.DepositReferences);

        Assert.NotNull(journalMismatch);
        Assert.Equal("SETTLEMENT_AMOUNT_MISMATCH", journalMismatch!.EvaluatorReasonCode);
        Assert.Single(journalMismatch.SettlementJournals);
        Assert.Contains("Financial posting evidence exists", journalMismatch.SettlementEvidenceMessage);
        Assert.NotNull(accountMismatch);
        Assert.True(accountMismatch!.HasBankAccountConflict);

        database.Context.ChangeTracker.Clear();
        Assert.Equal(before, await SnapshotAsync(database.Context));
    }

    [Fact]
    public async Task FiltersSummaryAndPagination_AreAppliedWithoutChangingCandidateTruth()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var scenario = await SeedScenarioAsync(database.Context);
        var service = Service(database.Context);

        var historical = await service.GetIndexAsync(new FinancialReconciliationQuery
        {
            Provenance = ReconciliationProvenanceFilter.HistoricalOrUnknown,
            ChequeStatus = ChequeStatus.Received,
            PageSize = 2,
            Page = 1
        }, "Admin");

        Assert.Equal(3, historical.TotalRecords);
        Assert.Equal(3, historical.Records.Count);
        Assert.Equal(100, historical.PageSize);
        Assert.Equal(1, historical.TotalPages);
        Assert.Equal(3, historical.Summary.HistoricalOrUnknownRecords);
        Assert.Equal(0, historical.Summary.V2InconsistentRecords);
        Assert.All(historical.Records, item => Assert.Equal(ChequeStatus.Received, item.ChequeStatus));

        var searched = await service.GetIndexAsync(new FinancialReconciliationQuery
        {
            Search = "LEG-SENT"
        }, "Admin");
        Assert.Equal(scenario.LegacyClearSentId, Assert.Single(searched.Records).PaymentId);

        var amount = await service.GetIndexAsync(new FinancialReconciliationQuery
        {
            MinimumAmount = 850m,
            MaximumAmount = 950m
        }, "Admin");
        Assert.All(amount.Records, item => Assert.InRange(item.Amount, 850m, 950m));
    }

    [Fact]
    public async Task IndexQueriesRemainBoundedAsReviewRowsIncrease()
    {
        var counter = new CommandCounterInterceptor();
        await using var database = await SqliteTestDatabase.CreateAsync([counter]);
        var scenario = await SeedBaseAsync(database.Context);
        for (var index = 0; index < 60; index++)
        {
            database.Context.Payments.Add(Payment(
                scenario.ContractId,
                100m + index,
                TypeOfPayment.Cheque,
                State.PendingPayment,
                workflow: null,
                cheque: Cheque($"PERF-{index}", 100m + index, ChequeStatus.Received)));
        }
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();
        counter.Reset();

        var model = await Service(database.Context).GetIndexAsync(
            new FinancialReconciliationQuery { PageSize = 20 },
            "Admin");

        Assert.Equal(60, model.TotalRecords);
        Assert.Equal(20, model.Records.Count);
        // One bounded query now loads durable reconciliation executions for the
        // whole page and one bounded query loads post-ledger Bank Account
        // transactions; row growth must still never produce per-Payment queries.
        // SQL filter options and summary add a fixed five queries, independent of row count.
        Assert.InRange(counter.ReadCommands, 1, 15);
        Assert.Equal(0, counter.WriteCommands);
        Assert.Empty(database.Context.ChangeTracker.Entries());
    }

    private static FinancialReconciliationService Service(AppDbContext context) =>
        new(context, new PaymentFinancialCollectionEvaluator(context));

    private static async Task<Scenario> SeedScenarioAsync(AppDbContext context)
    {
        var baseScenario = await SeedBaseAsync(context);
        var account = await context.BankAccounts.SingleAsync(account => account.Id == baseScenario.AccountId);
        var secondAccount = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Second Context Account",
            AccountValue = 4_200m,
        });
        context.BankAccounts.Add(secondAccount);
        var batch = TestDataBuilder.Audit(new ChequeBankBatch
        {
            BatchNumber = "RECON-BATCH-1",
            SubmissionDate = new DateTime(2026, 3, 1),
            BankAccountsId = account.Id,
            Notes = string.Empty,
            BankReceiptReference = "BANK-REF-1",
            BankReceiptAttachment = "batch-receipt.pdf"
        });
        context.ChequeBankBatches.Add(batch);
        await context.SaveChangesAsync();

        var validCash = Payment(baseScenario.ContractId, 100m, TypeOfPayment.Cash, State.ClearPayment,
            PaymentWorkflowGeneration.V2);
        validCash.Cash = TestDataBuilder.Audit(new Cash
        {
            Amount = 100m,
            ReceivedDate = new DateTime(2026, 1, 2),
            BankStateAtt = string.Empty,
            DepositRecAtt = string.Empty
        });
        var outstandingCash = Payment(baseScenario.ContractId, 200m, TypeOfPayment.Cash, State.PendingPayment,
            PaymentWorkflowGeneration.V2);
        var awaiting = Payment(baseScenario.ContractId, 300m, TypeOfPayment.Cheque, State.PendingPayment,
            PaymentWorkflowGeneration.V2, Cheque("V2-AWAIT", 300m, ChequeStatus.Received));
        var returned = Payment(baseScenario.ContractId, 400m, TypeOfPayment.Cheque, State.BouncePayment,
            PaymentWorkflowGeneration.V2,
            Cheque("V2-RETURN", 400m, ChequeStatus.Returned, account.Id, batch,
                returnedDate: new DateTime(2026, 3, 5), returnReason: "Insufficient funds"));
        var validClearance = Payment(baseScenario.ContractId, 500m, TypeOfPayment.Cheque, State.ClearPayment,
            PaymentWorkflowGeneration.V2,
            Cheque("V2-CLEAR", 500m, ChequeStatus.Withdrawn, account.Id, batch,
                clearedDate: new DateTime(2026, 3, 8)));

        var legacyClearReceived = Payment(baseScenario.ContractId, 600m, TypeOfPayment.Cheque, State.ClearPayment,
            null, Cheque("LEG-RECEIVED", 600m, ChequeStatus.Received));
        var legacyClearSent = Payment(baseScenario.ContractId, 700m, TypeOfPayment.Cheque, State.ClearPayment,
            null, Cheque("LEG-SENT", 700m, ChequeStatus.SentToBank, account.Id, batch));
        var legacyClearWithdrawn = Payment(baseScenario.ContractId, 800m, TypeOfPayment.Cheque, State.ClearPayment,
            null, Cheque("LEG-WITHDRAWN", 800m, ChequeStatus.Withdrawn, account.Id, batch,
                clearedDate: new DateTime(2026, 3, 9)));
        var legacyBounceReceived = Payment(baseScenario.ContractId, 900m, TypeOfPayment.Cheque, State.BouncePayment,
            null, Cheque("LEG-BOUNCE", 900m, ChequeStatus.Received));
        var legacyPendingReceived = Payment(baseScenario.ContractId, 1_000m, TypeOfPayment.Cheque, State.PendingPayment,
            null, Cheque("LEG-PENDING", 1_000m, ChequeStatus.Received));
        var v2MissingJournal = Payment(baseScenario.ContractId, 1_100m, TypeOfPayment.Cheque, State.ClearPayment,
            PaymentWorkflowGeneration.V2,
            Cheque("V2-NO-JOURNAL", 1_100m, ChequeStatus.Withdrawn, account.Id, batch,
                clearedDate: new DateTime(2026, 3, 10)));
        var v2AmountMismatch = Payment(baseScenario.ContractId, 1_200m, TypeOfPayment.Cheque, State.PendingPayment,
            PaymentWorkflowGeneration.V2, Cheque("V2-AMOUNT", 1_201m, ChequeStatus.Received));
        var v2AccountMismatch = Payment(baseScenario.ContractId, 1_300m, TypeOfPayment.Cheque, State.ClearPayment,
            PaymentWorkflowGeneration.V2,
            Cheque("V2-ACCOUNT", 1_300m, ChequeStatus.Withdrawn, account.Id, batch,
                clearedDate: new DateTime(2026, 3, 11)));
        var v2StateConflict = Payment(baseScenario.ContractId, 1_400m, TypeOfPayment.Cheque, State.ClearPayment,
            PaymentWorkflowGeneration.V2, Cheque("V2-STATE", 1_400m, ChequeStatus.Received));
        var v2OwnershipConflict = Payment(baseScenario.ContractId, 1_500m, TypeOfPayment.Cheque, State.PendingPayment,
            PaymentWorkflowGeneration.V2, Cheque("V2-OWNER", 1_500m, ChequeStatus.Received));
        var v2JournalAmountMismatch = Payment(baseScenario.ContractId, 1_600m, TypeOfPayment.Cheque, State.ClearPayment,
            PaymentWorkflowGeneration.V2,
            Cheque("V2-JOURNAL-AMOUNT", 1_600m, ChequeStatus.Withdrawn, account.Id, batch,
                clearedDate: new DateTime(2026, 3, 12)));

        context.Payments.AddRange(validCash, outstandingCash, awaiting, returned, validClearance,
            legacyClearReceived, legacyClearSent, legacyClearWithdrawn, legacyBounceReceived,
            legacyPendingReceived, v2MissingJournal, v2AmountMismatch, v2AccountMismatch,
            v2StateConflict, v2OwnershipConflict, v2JournalAmountMismatch);
        await context.SaveChangesAsync();

        context.ChequeSettlementJournals.AddRange(
            TestDataBuilder.Audit(new ChequeSettlementJournal
            {
                PaymentId = validClearance.Id,
                ChequeId = validClearance.ChqeueId!.Value,
                BankAccountId = account.Id,
                Amount = validClearance.Amount,
                SettlementType = ChequeSettlementType.Clearance,
                SettlementDate = validClearance.Chqeue!.DateOfCollect!.Value
            }),
            TestDataBuilder.Audit(new ChequeSettlementJournal
            {
                PaymentId = v2AccountMismatch.Id,
                ChequeId = v2AccountMismatch.ChqeueId!.Value,
                BankAccountId = secondAccount.Id,
                Amount = v2AccountMismatch.Amount,
                SettlementType = ChequeSettlementType.Clearance,
                SettlementDate = v2AccountMismatch.Chqeue!.DateOfCollect!.Value
            }),
            TestDataBuilder.Audit(new ChequeSettlementJournal
            {
                PaymentId = v2JournalAmountMismatch.Id,
                ChequeId = v2JournalAmountMismatch.ChqeueId!.Value,
                BankAccountId = account.Id,
                Amount = v2JournalAmountMismatch.Amount - 1m,
                SettlementType = ChequeSettlementType.Clearance,
                SettlementDate = v2JournalAmountMismatch.Chqeue!.DateOfCollect!.Value
            }));
        await context.SaveChangesAsync();
        // Simulate a historical cross-owner conflict. Fix B prevents this state
        // through normal SaveChanges, while the reconciliation workspace must
        // remain able to diagnose databases that already contain it.
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Deposit
                (Version, DepositType, CashId, ChequeWithOutDateId, ChequeId,
                 InsideAccount, Reforms, CreateDate, UpdatedDate, IsDeleted,
                 CreatedByUser, UpdatedByUser)
            VALUES
                ({Guid.NewGuid()}, {(int)DepositType.Cheque}, NULL, NULL, {v2OwnershipConflict.ChqeueId},
                 0, 0, {DateTime.Now}, NULL, 0,
                 {TestDataBuilder.AuditUserId}, {TestDataBuilder.AuditUserId})
            """);
        context.ChangeTracker.Clear();

        return new Scenario(
            validCash.Id, outstandingCash.Id, awaiting.Id, returned.Id, validClearance.Id,
            legacyClearReceived.Id, legacyClearSent.Id, legacyClearWithdrawn.Id,
            legacyBounceReceived.Id, legacyPendingReceived.Id, v2MissingJournal.Id,
            v2AmountMismatch.Id, v2AccountMismatch.Id, v2StateConflict.Id, v2OwnershipConflict.Id,
            v2JournalAmountMismatch.Id);
    }

    private static async Task<BaseScenario> SeedBaseAsync(AppDbContext context)
    {
        await TestDataBuilder.SeedAuditUserAsync(context);
        var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Reconciliation Owner");
        var project = TestDataBuilder.Project("Reconciliation Project");
        var tenant = TestDataBuilder.Tenant("reconciliation");
        var deposit = TestDataBuilder.Deposit();
        context.AddRange(owner, project, tenant, deposit);
        await context.SaveChangesAsync();
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Reconciliation Account",
            AccountValue = 8_000m,
        });
        context.BankAccounts.Add(account);
        await context.SaveChangesAsync();
        project.BankAccountsId = account.Id;
        var unit = TestDataBuilder.Unit(project.Id, "R-101");
        context.Units.Add(unit);
        await context.SaveChangesAsync();
        var contract = TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
        contract.InvoiceNo = "RECON-CONTRACT-1";
        context.Contracts.Add(contract);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        return new BaseScenario(owner.Id, account.Id, contract.Id);
    }

    private static PaymentEntity Payment(
        int contractId,
        decimal amount,
        TypeOfPayment method,
        State state,
        PaymentWorkflowGeneration? workflow,
        Cheque? cheque = null) => TestDataBuilder.Audit(new PaymentEntity
    {
        ContractId = contractId,
        Amount = amount,
        Date = new DateTime(2026, 6, 1).AddDays((double)(amount / 100m)),
        ObligationPeriodStart = new DateTime(2026, 6, 1),
        ObligationPeriodEnd = new DateTime(2026, 6, 30),
        Type = PaymentType.RentPayment,
        TypeOfPayment = method,
        State = state,
        WorkflowGeneration = workflow,
        Chqeue = cheque!,
        Notes = string.Empty
    });

    private static Cheque Cheque(
        string number,
        decimal amount,
        ChequeStatus status,
        int? accountId = null,
        ChequeBankBatch? batch = null,
        DateTime? clearedDate = null,
        DateTime? returnedDate = null,
        string returnReason = "") => TestDataBuilder.Audit(new Cheque
    {
        ChequeNo = number,
        BankName = "Evidence Bank",
        Amount = amount,
        ReceivedDate = new DateTime(2026, 2, 15),
        Status = status,
        DateInsideAccount = status == ChequeStatus.Received ? null : batch?.SubmissionDate,
        DateOfCollect = clearedDate,
        ReturnedDate = returnedDate,
        ReturnReason = returnReason,
        BankAccountsId = accountId,
        BankBatch = batch,
        CopyAtt = "cheque-copy.pdf",
        DateOfCollectAtt = clearedDate.HasValue ? "collection.pdf" : string.Empty,
        BankStateAtt = status == ChequeStatus.Received ? string.Empty : "statement.pdf"
    });

    private static async Task<string> SnapshotAsync(AppDbContext context)
    {
        var payments = await context.Payments.AsNoTracking().OrderBy(item => item.Id)
            .Select(item => $"P:{item.Id}:{item.State}:{item.WorkflowGeneration}:{item.Amount}:{item.Version}:{item.UpdatedDate}")
            .ToListAsync();
        var cheques = await context.Cheques.AsNoTracking().OrderBy(item => item.Id)
            .Select(item => $"C:{item.Id}:{item.Status}:{item.Amount}:{item.BankAccountsId}:{item.Version}:{item.UpdatedDate}")
            .ToListAsync();
        var accounts = await context.BankAccounts.AsNoTracking().OrderBy(item => item.Id)
            .Select(item => $"A:{item.Id}:{item.AccountValue}:{item.Version}:{item.UpdatedDate}")
            .ToListAsync();
        var journals = await context.ChequeSettlementJournals.AsNoTracking().OrderBy(item => item.Id)
            .Select(item => $"J:{item.Id}:{item.Amount}:{item.BankAccountId}:{item.Version}:{item.UpdatedDate}")
            .ToListAsync();
        return string.Join('|', payments.Concat(cheques).Concat(accounts).Concat(journals));
    }

    private sealed record BaseScenario(int OwnerId, int AccountId, int ContractId);
    private sealed record Scenario(
        int ValidCashId,
        int OutstandingCashId,
        int AwaitingChequeId,
        int ReturnedChequeId,
        int ValidClearanceId,
        int LegacyClearReceivedId,
        int LegacyClearSentId,
        int LegacyClearWithdrawnId,
        int LegacyBounceReceivedId,
        int LegacyPendingReceivedId,
        int V2MissingJournalId,
        int V2AmountMismatchId,
        int V2AccountMismatchId,
        int V2StateConflictId,
        int V2OwnershipConflictId,
        int V2JournalAmountMismatchId);

    private sealed class CommandCounterInterceptor : DbCommandInterceptor
    {
        public int ReadCommands { get; private set; }
        public int WriteCommands { get; private set; }
        public void Reset() { ReadCommands = 0; WriteCommands = 0; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Record(command);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            WriteCommands++;
            return ValueTask.FromResult(result);
        }

        private void Record(DbCommand command)
        {
            if (command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
                ReadCommands++;
            else
                WriteCommands++;
        }
    }
}
