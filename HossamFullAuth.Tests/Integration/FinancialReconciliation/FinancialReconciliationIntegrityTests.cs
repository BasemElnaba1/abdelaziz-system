using System.Data.Common;
using System.Reflection;
using HossamFullAuth.Controllers.FinancialReconciliation;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FinancialReconciliation;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Tests.Integration.FinancialReconciliation;

public sealed class FinancialReconciliationIntegrityTests
{
    [Theory]
    [InlineData(IntegrityKind.AlreadyPosted, FinancialCollectionStatus.Collected)]
    [InlineData(IntegrityKind.PostedNow, FinancialCollectionStatus.Collected)]
    [InlineData(IntegrityKind.Returned, FinancialCollectionStatus.Returned)]
    [InlineData(IntegrityKind.Placeholder, FinancialCollectionStatus.Outstanding)]
    public async Task ValidExecutedOutcome_IsHealthy_AndCurrentBalanceIsNotFrozen(
        IntegrityKind kind,
        FinancialCollectionStatus expectedStatus)
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var record = await scenario.AddAsync(kind);
        var initial = (await scenario.Evaluator.EvaluateAsync(record.ExecutionId))!;
        Assert.Equal(initial.Status, await IntegrityStatusQuery.Build(scenario.Context).Where(x => x.ExecutionId == record.ExecutionId).Select(x => x.Status).SingleAsync());

        Assert.Equal(FinancialReconciliationIntegrityStatus.Healthy, initial.Status);
        Assert.Equal(expectedStatus, initial.EvaluatorStatus);
        Assert.Empty(initial.Issues);
        if (kind is IntegrityKind.AlreadyPosted or IntegrityKind.Returned or IntegrityKind.Placeholder)
            Assert.Null(record.JournalId);
        if (kind == IntegrityKind.PostedNow)
            Assert.NotNull(record.JournalId);

        await scenario.Context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE BankAccount SET AccountValue = AccountValue + 777 WHERE Id = {record.AccountId}");
        scenario.Context.ChangeTracker.Clear();

        Assert.Equal(FinancialReconciliationIntegrityStatus.Healthy,
            (await scenario.Evaluator.EvaluateAsync(record.ExecutionId))!.Status);
    }

    [Theory]
    [InlineData(IntegrityCorruption.CollectedPaymentState)]
    [InlineData(IntegrityCorruption.CollectedChequeState)]
    [InlineData(IntegrityCorruption.ReturnedPaymentState)]
    [InlineData(IntegrityCorruption.ReturnedChequeState)]
    [InlineData(IntegrityCorruption.PlaceholderRelinked)]
    public async Task CurrentStateDrift_IsDetectedWithoutRepair(IntegrityCorruption corruption)
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var kind = corruption switch
        {
            IntegrityCorruption.ReturnedPaymentState or IntegrityCorruption.ReturnedChequeState => IntegrityKind.Returned,
            IntegrityCorruption.PlaceholderRelinked => IntegrityKind.Placeholder,
            _ => IntegrityKind.AlreadyPosted
        };
        var record = await scenario.AddAsync(kind);
        await scenario.CorruptAsync(record, corruption);
        var before = await scenario.SnapshotAsync(record);

        var result = (await scenario.Evaluator.EvaluateAsync(record.ExecutionId))!;
        Assert.Equal(result.Status, await IntegrityStatusQuery.Build(scenario.Context).Where(x => x.ExecutionId == record.ExecutionId).Select(x => x.Status).SingleAsync());

        Assert.NotEqual(FinancialReconciliationIntegrityStatus.Healthy, result.Status);
        Assert.Contains(result.Issues, issue => issue.ReasonCode is
            FinancialReconciliationIntegrityReasonCode.PaymentStateMismatch
            or FinancialReconciliationIntegrityReasonCode.ChequeStateMismatch
            or FinancialReconciliationIntegrityReasonCode.RelationshipMismatch);
        Assert.Equal(before, await scenario.SnapshotAsync(record));
    }

    [Theory]
    [InlineData(JournalCorruption.Missing)]
    [InlineData(JournalCorruption.WrongPayment)]
    [InlineData(JournalCorruption.WrongCheque)]
    [InlineData(JournalCorruption.WrongAmount)]
    [InlineData(JournalCorruption.WrongAccount)]
    [InlineData(JournalCorruption.WrongDate)]
    public async Task PostingJournalCorruption_IsCritical(JournalCorruption corruption)
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var record = await scenario.AddAsync(IntegrityKind.PostedNow);
        await scenario.CorruptJournalAsync(record, corruption);

        var result = (await scenario.Evaluator.EvaluateAsync(record.ExecutionId))!;
        Assert.Equal(result.Status, await IntegrityStatusQuery.Build(scenario.Context).Where(x => x.ExecutionId == record.ExecutionId).Select(x => x.Status).SingleAsync());

        Assert.Equal(FinancialReconciliationIntegrityStatus.CriticalConflict, result.Status);
        Assert.Contains(result.Issues, issue => issue.ReasonCode is
            FinancialReconciliationIntegrityReasonCode.SettlementJournalMissing
            or FinancialReconciliationIntegrityReasonCode.SettlementJournalMismatch
            or FinancialReconciliationIntegrityReasonCode.BankAccountMismatch
            or FinancialReconciliationIntegrityReasonCode.SettlementDateMismatch);
    }

    [Theory]
    [InlineData(IntegrityKind.Returned)]
    [InlineData(IntegrityKind.Placeholder)]
    public async Task OutcomeThatMustNotHaveJournal_DetectsUnexpectedPosting(IntegrityKind kind)
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var record = await scenario.AddAsync(kind);
        await scenario.AddUnexpectedJournalAsync(record);

        var result = (await scenario.Evaluator.EvaluateAsync(record.ExecutionId))!;
        Assert.Equal(result.Status, await IntegrityStatusQuery.Build(scenario.Context).Where(x => x.ExecutionId == record.ExecutionId).Select(x => x.Status).SingleAsync());

        Assert.Equal(FinancialReconciliationIntegrityStatus.CriticalConflict, result.Status);
        Assert.Contains(result.Issues,
            issue => issue.ReasonCode == FinancialReconciliationIntegrityReasonCode.SettlementJournalUnexpected);
        Assert.Contains(kind == IntegrityKind.Returned ? "compensating" : "settlement",
            result.BusinessMessage + string.Join(' ', result.Issues.Select(item => item.BusinessMessage)),
            StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(ExecutionCorruption.CaseStatus)]
    [InlineData(ExecutionCorruption.Decision)]
    [InlineData(ExecutionCorruption.Amount)]
    [InlineData(ExecutionCorruption.Relationship)]
    [InlineData(ExecutionCorruption.Duplicate)]
    [InlineData(ExecutionCorruption.WorkflowGeneration)]
    [InlineData(ExecutionCorruption.BalanceArithmetic)]
    public async Task ExecutionOrApprovalCorruption_IsCritical(ExecutionCorruption corruption)
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var kind = corruption == ExecutionCorruption.BalanceArithmetic
            ? IntegrityKind.PostedNow
            : IntegrityKind.AlreadyPosted;
        var record = await scenario.AddAsync(kind);
        await scenario.CorruptExecutionAsync(record, corruption);

        var result = (await scenario.Evaluator.EvaluateAsync(record.ExecutionId))!;
        Assert.Equal(result.Status, await IntegrityStatusQuery.Build(scenario.Context).Where(x => x.ExecutionId == record.ExecutionId).Select(x => x.Status).SingleAsync());

        Assert.Equal(FinancialReconciliationIntegrityStatus.CriticalConflict, result.Status);
        Assert.NotEmpty(result.Issues);
    }

    [Theory]
    [InlineData(IntegrityKind.AlreadyPosted)]
    [InlineData(IntegrityKind.PostedNow)]
    [InlineData(IntegrityKind.Returned)]
    public async Task RequiredApprovalEvidenceMissing_IsCritical(IntegrityKind kind)
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var record = await scenario.AddAsync(kind);
        await scenario.Context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE FinancialReconciliationEvidence SET IsDeleted = 1 WHERE ReconciliationCaseId = {record.CaseId}");
        scenario.Context.ChangeTracker.Clear();

        var result = (await scenario.Evaluator.EvaluateAsync(record.ExecutionId))!;
        Assert.Equal(result.Status, await IntegrityStatusQuery.Build(scenario.Context).Where(x => x.ExecutionId == record.ExecutionId).Select(x => x.Status).SingleAsync());

        Assert.Equal(FinancialReconciliationIntegrityStatus.CriticalConflict, result.Status);
        Assert.Contains(result.Issues,
            issue => issue.ReasonCode == FinancialReconciliationIntegrityReasonCode.EvidenceMissing);
    }

    [Fact]
    public async Task EvidenceMovedToAnotherCase_DamagesOriginalAuditTrailAndIsDetected()
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var original = await scenario.AddAsync(IntegrityKind.AlreadyPosted);
        var other = await scenario.AddAsync(IntegrityKind.AlreadyPosted);
        await scenario.Context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE FinancialReconciliationEvidence SET ReconciliationCaseId = {other.CaseId} WHERE ReconciliationCaseId = {original.CaseId}");
        scenario.Context.ChangeTracker.Clear();

        var result = (await scenario.Evaluator.EvaluateAsync(original.ExecutionId))!;

        Assert.Equal(FinancialReconciliationIntegrityStatus.CriticalConflict, result.Status);
        Assert.Contains(result.Issues,
            issue => issue.ReasonCode == FinancialReconciliationIntegrityReasonCode.EvidenceMissing);
    }

    [Fact]
    public async Task PreservedPlaceholderChequeMarkedDeleted_IsCritical()
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var record = await scenario.AddAsync(IntegrityKind.Placeholder);
        await scenario.Context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Cheque SET IsDeleted = 1 WHERE Id = {record.ChequeId}");
        scenario.Context.ChangeTracker.Clear();

        var result = (await scenario.Evaluator.EvaluateAsync(record.ExecutionId))!;
        Assert.Equal(result.Status, await IntegrityStatusQuery.Build(scenario.Context).Where(x => x.ExecutionId == record.ExecutionId).Select(x => x.Status).SingleAsync());

        Assert.Equal(FinancialReconciliationIntegrityStatus.CriticalConflict, result.Status);
        Assert.Contains(result.Issues,
            issue => issue.ReasonCode == FinancialReconciliationIntegrityReasonCode.OriginalChequeMissing);
    }

    [Fact]
    public async Task HistoricalAlreadyPosted_WithMatchingNewJournal_IsCriticalDuplicatePostingEvidence()
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var record = await scenario.AddAsync(IntegrityKind.AlreadyPosted);
        await scenario.AddUnexpectedJournalAsync(record);

        var result = (await scenario.Evaluator.EvaluateAsync(record.ExecutionId))!;
        Assert.Equal(result.Status, await IntegrityStatusQuery.Build(scenario.Context).Where(x => x.ExecutionId == record.ExecutionId).Select(x => x.Status).SingleAsync());

        Assert.Equal(FinancialReconciliationIntegrityStatus.CriticalConflict, result.Status);
        Assert.Contains(result.Issues,
            issue => issue.ReasonCode == FinancialReconciliationIntegrityReasonCode.SettlementJournalUnexpected);
    }

    [Theory]
    [InlineData(CurrentFactCorruption.PaymentAmount)]
    [InlineData(CurrentFactCorruption.ChequeAmount)]
    [InlineData(CurrentFactCorruption.SettlementDate)]
    [InlineData(CurrentFactCorruption.BankAccount)]
    [InlineData(CurrentFactCorruption.ReturnReason)]
    public async Task CurrentAmountAccountOrDateConflict_IsCritical(CurrentFactCorruption corruption)
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var kind = corruption == CurrentFactCorruption.ReturnReason
            ? IntegrityKind.Returned
            : IntegrityKind.AlreadyPosted;
        var record = await scenario.AddAsync(kind);
        await scenario.CorruptCurrentFactAsync(record, corruption);

        var result = (await scenario.Evaluator.EvaluateAsync(record.ExecutionId))!;
        Assert.Equal(result.Status, await IntegrityStatusQuery.Build(scenario.Context).Where(x => x.ExecutionId == record.ExecutionId).Select(x => x.Status).SingleAsync());

        Assert.Equal(FinancialReconciliationIntegrityStatus.CriticalConflict, result.Status);
    }

    [Theory]
    [InlineData(IntegrityKind.AlreadyPosted, FinancialCollectionStatus.ReviewRequired)]
    [InlineData(IntegrityKind.Returned, FinancialCollectionStatus.Collected)]
    public async Task HealthyEvidenceButEvaluatorDisagrees_IsCritical(
        IntegrityKind kind,
        FinancialCollectionStatus forcedStatus)
    {
        await using var scenario = await IntegrityScenario.CreateAsync(new ForcedEvaluator(forcedStatus));
        var record = await scenario.AddAsync(kind);

        var result = (await scenario.Evaluator.EvaluateAsync(record.ExecutionId))!;

        Assert.Equal(FinancialReconciliationIntegrityStatus.CriticalConflict, result.Status);
        Assert.Contains(result.Issues,
            issue => issue.ReasonCode == FinancialReconciliationIntegrityReasonCode.EvaluatorMismatch);
    }

    [Fact]
    public async Task MalformedPostingExecution_DoesNotRemainCollectedInCentralEvaluator()
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var record = await scenario.AddAsync(IntegrityKind.PostedNow);
        await scenario.Context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ChequeSettlementJournal SET IsDeleted = 1 WHERE Id = {record.JournalId!.Value}");
        scenario.Context.ChangeTracker.Clear();

        var evaluation = (await new PaymentFinancialCollectionEvaluator(scenario.Context)
            .EvaluateManyAsync([record.PaymentId]))[record.PaymentId];

        Assert.Equal(FinancialCollectionStatus.ReviewRequired, evaluation.Status);
    }

    [Fact]
    public async Task BatchEvaluation_IsBounded_AndDoesNotMutateAnything()
    {
        var counter = new CommandCounterInterceptor();
        await using var scenario = await IntegrityScenario.CreateAsync(null, counter);
        var records = new List<IntegrityRecord>();
        for (var index = 0; index < 12; index++)
            records.Add(await scenario.AddAsync((IntegrityKind)(index % 4)));
        var before = await scenario.SnapshotAllAsync();
        counter.Reset();

        var results = await scenario.Evaluator.EvaluateManyAsync(records.Select(item => item.ExecutionId).ToArray());

        Assert.Equal(12, results.Count);
        Assert.All(results.Values, result => Assert.True(result.IsHealthy));
        // The post-ledger Bank Account transaction evidence is loaded with one
        // additional bounded query for the whole batch, never per record.
        Assert.InRange(counter.Count, 1, 9);
        Assert.Equal(before, await scenario.SnapshotAllAsync());
    }

    [Fact]
    public async Task IntegrityWorkspace_IsAdminOnly_ReadOnly_Filterable_AndHasNoMutationEndpoint()
    {
        await using var scenario = await IntegrityScenario.CreateAsync();
        var record = await scenario.AddAsync(IntegrityKind.AlreadyPosted);
        var before = await scenario.SnapshotAsync(record);
        var admin = scenario.Workspace(new TestCurrentUser(true, ApplicationRoles.Admin));
        var unauthorized = scenario.Workspace(new TestCurrentUser(false));
        var owner = scenario.Workspace(new TestCurrentUser(true, ApplicationRoles.Owner));

        var index = await admin.GetIndexAsync(new FinancialReconciliationIntegrityFilter
            { PaymentId = record.PaymentId, IntegrityStatus = FinancialReconciliationIntegrityStatus.Healthy }, "Admin");
        var details = await admin.GetDetailsAsync(record.ExecutionId, "Admin");

        Assert.NotNull(index);
        Assert.Single(index!.Records);
        Assert.Equal(1, index.Summary.Healthy);
        Assert.NotNull(details);
        Assert.Equal(FinancialReconciliationIntegrityStatus.Healthy, details!.Evaluation.Status);
        Assert.Null(await unauthorized.GetIndexAsync(new(), "Anonymous"));
        Assert.Null(await owner.GetDetailsAsync(record.ExecutionId, "Owner"));
        Assert.Equal(before, await scenario.SnapshotAsync(record));

        var controller = typeof(FinancialReconciliationIntegrityController);
        var authorize = controller.GetCustomAttribute<AuthorizeAttribute>();
        Assert.Equal(AuthorizationPolicies.AdministratorsOnly, authorize?.Policy);
        Assert.All(controller.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly),
            method => Assert.NotNull(method.GetCustomAttribute<HttpGetAttribute>()));
        Assert.DoesNotContain(controller.GetMethods(),
            method => method.GetCustomAttribute<HttpPostAttribute>() != null);
    }

    public enum IntegrityKind { AlreadyPosted, PostedNow, Returned, Placeholder }
    public enum IntegrityCorruption
    {
        CollectedPaymentState,
        CollectedChequeState,
        ReturnedPaymentState,
        ReturnedChequeState,
        PlaceholderRelinked
    }
    public enum JournalCorruption { Missing, WrongPayment, WrongCheque, WrongAmount, WrongAccount, WrongDate }
    public enum CurrentFactCorruption { PaymentAmount, ChequeAmount, SettlementDate, BankAccount, ReturnReason }
    public enum ExecutionCorruption
    {
        CaseStatus,
        Decision,
        Amount,
        Relationship,
        Duplicate,
        WorkflowGeneration,
        BalanceArithmetic
    }

    private sealed class IntegrityScenario : IAsyncDisposable
    {
        private IntegrityScenario(
            SqliteTestDatabase database,
            IPaymentFinancialCollectionEvaluator financialEvaluator)
        {
            Database = database;
            FinancialEvaluator = financialEvaluator;
            Evaluator = new FinancialReconciliationIntegrityEvaluator(Context, financialEvaluator);
        }

        private SqliteTestDatabase Database { get; }
        private IPaymentFinancialCollectionEvaluator FinancialEvaluator { get; }
        public AppDbContext Context => Database.Context;
        public FinancialReconciliationIntegrityEvaluator Evaluator { get; }

        public static async Task<IntegrityScenario> CreateAsync(
            IPaymentFinancialCollectionEvaluator? financialEvaluator = null,
            params IInterceptor[] interceptors)
        {
            var database = await SqliteTestDatabase.CreateAsync(interceptors);
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            return new IntegrityScenario(
                database,
                financialEvaluator ?? new PaymentFinancialCollectionEvaluator());
        }

        public FinancialReconciliationIntegrityService Workspace(ICurrentUser user) =>
            new(Context, Evaluator, user);

        public async Task<IntegrityRecord> AddAsync(IntegrityKind kind)
        {
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var project = TestDataBuilder.Project($"Integrity {suffix}");
            var tenant = TestDataBuilder.Tenant(suffix);
            var deposit = TestDataBuilder.Deposit();
            var ownerId = await Context.Owners.AsNoTracking().Select(item => item.Id).FirstOrDefaultAsync();
            if (ownerId == 0)
            {
                var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, $"Integrity Owner {suffix}");
                Context.Owners.Add(owner);
                await Context.SaveChangesAsync();
                ownerId = owner.Id;
            }
            Context.AddRange(project, tenant, deposit);
            await Context.SaveChangesAsync();
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = $"Integrity Account {suffix}",
                AccountValue = 6_000m,
            });
            var otherAccount = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = $"Other Account {suffix}",
                AccountValue = 2_000m,
            });
            Context.BankAccounts.AddRange(account, otherAccount);
            await Context.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id, $"INT-{suffix}");
            Context.Units.Add(unit);
            await Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            Context.Contracts.Add(contract);
            await Context.SaveChangesAsync();

            var amount = 1_000m;
            var settlementDate = new DateTime(2026, 3, 5);
            var returnDate = new DateTime(2026, 3, 6);
            var returnReason = "Returned by the issuing bank after review.";
            var beforePayment = kind switch
            {
                IntegrityKind.AlreadyPosted => State.ClearPayment,
                IntegrityKind.Returned => State.BouncePayment,
                _ => State.PendingPayment
            };
            var beforeCheque = kind == IntegrityKind.Placeholder
                ? ChequeStatus.Received
                : ChequeStatus.SentToBank;
            var currentPayment = kind switch
            {
                IntegrityKind.Returned => State.BouncePayment,
                IntegrityKind.Placeholder => State.PendingPayment,
                _ => State.ClearPayment
            };
            var currentCheque = kind switch
            {
                IntegrityKind.Returned => ChequeStatus.Returned,
                IntegrityKind.Placeholder => ChequeStatus.Received,
                _ => ChequeStatus.Withdrawn
            };
            var cheque = TestDataBuilder.Audit(new Cheque
            {
                ChequeNo = $"INT-{suffix}",
                BankName = "Integrity Bank",
                Amount = amount,
                ReceivedDate = new DateTime(2026, 2, 1),
                DateInsideAccount = kind == IntegrityKind.Placeholder ? null : new DateTime(2026, 3, 1),
                DateOfCollect = kind is IntegrityKind.AlreadyPosted or IntegrityKind.PostedNow ? settlementDate : null,
                ReturnedDate = kind == IntegrityKind.Returned ? returnDate : null,
                ReturnReason = kind == IntegrityKind.Returned ? returnReason : string.Empty,
                Status = currentCheque,
                BankAccountsId = kind == IntegrityKind.Placeholder ? null : account.Id,
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                BankStateAtt = string.Empty
            });
            Context.Cheques.Add(cheque);
            await Context.SaveChangesAsync();
            var payment = TestDataBuilder.Audit(new PaymentEntity
            {
                ContractId = contract.Id,
                Amount = amount,
                Date = new DateTime(2026, 6, 1),
                ObligationPeriodStart = new DateTime(2026, 6, 1),
                ObligationPeriodEnd = new DateTime(2026, 6, 30),
                Type = PaymentType.RentPayment,
                TypeOfPayment = TypeOfPayment.Cheque,
                State = currentPayment,
                WorkflowGeneration = null,
                ChqeueId = kind == IntegrityKind.Placeholder ? null : cheque.Id,
                Notes = string.Empty
            });
            Context.Payments.Add(payment);
            await Context.SaveChangesAsync();

            var decision = kind switch
            {
                IntegrityKind.AlreadyPosted => FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted,
                IntegrityKind.PostedNow => FinancialReconciliationDecision.ConfirmClearanceRequiresPosting,
                IntegrityKind.Returned => FinancialReconciliationDecision.ConfirmChequeReturned,
                _ => FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists
            };
            var postingKnowledge = kind switch
            {
                IntegrityKind.AlreadyPosted => FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted,
                IntegrityKind.PostedNow => FinancialReconciliationPostingKnowledge.ConfirmedNotPosted,
                _ => FinancialReconciliationPostingKnowledge.NotApplicable
            };
            var now = new DateTime(2026, 3, 10, 12, 0, 0, DateTimeKind.Utc);
            var reconciliationCase = TestDataBuilder.Audit(new FinancialReconciliationCase
            {
                PaymentId = payment.Id,
                ChequeId = cheque.Id,
                IssueType = FinancialReconciliationIssueType.Other,
                ProposedDecision = decision,
                PostingKnowledge = postingKnowledge,
                ProposedBankAccountId = kind is IntegrityKind.AlreadyPosted or IntegrityKind.PostedNow
                    ? account.Id : null,
                ProposedSettlementDate = kind is IntegrityKind.AlreadyPosted or IntegrityKind.PostedNow
                    ? settlementDate : null,
                ProposedReturnDate = kind == IntegrityKind.Returned ? returnDate : null,
                ProposedReturnReason = kind == IntegrityKind.Returned ? returnReason : string.Empty,
                Notes = "Preserved approved reconciliation evidence and explanatory notes.",
                Status = FinancialReconciliationCaseStatus.Executed,
                SubmittedDate = now.AddHours(-2),
                SubmittedByUser = TestDataBuilder.AuditUserId,
                ApprovedDate = now.AddHours(-1),
                ApprovedByUser = TestDataBuilder.AuditUserId,
                SnapshotPaymentAmount = amount,
                SnapshotPaymentState = beforePayment,
                SnapshotWorkflowGeneration = null,
                SnapshotChequeId = cheque.Id,
                SnapshotChequeAmount = amount,
                SnapshotChequeStatus = beforeCheque,
                SnapshotChequeBankAccountId = kind == IntegrityKind.Placeholder ? null : account.Id,
                SnapshotChequeSentToBankDate = kind == IntegrityKind.Placeholder ? null : new DateTime(2026, 3, 1),
                SnapshotChequeReturnReason = string.Empty,
                SnapshotEvaluatorStatus = FinancialCollectionStatus.ReviewRequired,
                SnapshotEvaluatorReasonCode = "TEST_REVIEW_REQUIRED",
                SnapshotEvaluatorReason = "Isolated test record required approved reconciliation.",
                SnapshotSettlementJournalCount = 0,
                SnapshotSettlementJournalFingerprint = string.Empty,
                SnapshotExecutionFactsCaptured = true
            });
            Context.FinancialReconciliationCases.Add(reconciliationCase);
            await Context.SaveChangesAsync();
            var evidenceType = kind == IntegrityKind.Returned
                ? FinancialReconciliationEvidenceType.ReturnDocument
                : FinancialReconciliationEvidenceType.BankStatement;
            Context.FinancialReconciliationEvidence.Add(TestDataBuilder.Audit(
                new FinancialReconciliationEvidence
                {
                    ReconciliationCaseId = reconciliationCase.Id,
                    EvidenceType = evidenceType,
                    StorageKey = $"integrity/{suffix}.pdf",
                    OriginalFileName = $"integrity-{suffix}.pdf",
                    ContentType = "application/pdf",
                    Notes = "Preserved supporting evidence."
                }));
            await Context.SaveChangesAsync();

            ChequeSettlementJournal? journal = null;
            if (kind == IntegrityKind.PostedNow)
            {
                journal = TestDataBuilder.Audit(new ChequeSettlementJournal
                {
                    PaymentId = payment.Id,
                    ChequeId = cheque.Id,
                    BankAccountId = account.Id,
                    Amount = amount,
                    SettlementDate = settlementDate,
                    SettlementType = ChequeSettlementType.Clearance
                });
                Context.ChequeSettlementJournals.Add(journal);
                await Context.SaveChangesAsync();
            }
            var outcome = (FinancialReconciliationOutcome)(int)kind;
            var execution = TestDataBuilder.Audit(new FinancialReconciliationExecution
            {
                FinancialReconciliationCaseId = reconciliationCase.Id,
                PaymentId = payment.Id,
                ChequeId = cheque.Id,
                BankAccountId = kind is IntegrityKind.AlreadyPosted or IntegrityKind.PostedNow ? account.Id : null,
                Decision = decision,
                FinancialOutcome = outcome,
                Amount = amount,
                ConfirmedSettlementDate = kind is IntegrityKind.AlreadyPosted or IntegrityKind.PostedNow
                    ? settlementDate : null,
                ConfirmedReturnDate = kind == IntegrityKind.Returned ? returnDate : null,
                ConfirmedReturnReason = kind == IntegrityKind.Returned ? returnReason : string.Empty,
                SettlementJournalId = journal?.Id,
                PaymentStateBefore = beforePayment,
                PaymentStateAfter = currentPayment,
                ChequeStatusBefore = beforeCheque,
                ChequeStatusAfter = kind == IntegrityKind.Placeholder ? null : currentCheque,
                BankBalanceBefore = kind == IntegrityKind.PostedNow ? 5_000m : null,
                BankBalanceAfter = kind == IntegrityKind.PostedNow ? 6_000m : null,
                ExecutedDate = now,
                ExecutedByUser = TestDataBuilder.AuditUserId
            });
            Context.FinancialReconciliationExecutions.Add(execution);
            await Context.SaveChangesAsync();
            Context.ChangeTracker.Clear();
            return new IntegrityRecord(
                execution.Id, reconciliationCase.Id, payment.Id, cheque.Id, account.Id,
                otherAccount.Id, journal?.Id, amount, settlementDate);
        }

        public async Task CorruptAsync(IntegrityRecord record, IntegrityCorruption corruption)
        {
            switch (corruption)
            {
                case IntegrityCorruption.CollectedPaymentState:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Payment SET State = 1 WHERE Id = {record.PaymentId}");
                    break;
                case IntegrityCorruption.CollectedChequeState:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Cheque SET Status = 1, DateOfCollect = NULL WHERE Id = {record.ChequeId}");
                    break;
                case IntegrityCorruption.ReturnedPaymentState:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Payment SET State = 0 WHERE Id = {record.PaymentId}");
                    break;
                case IntegrityCorruption.ReturnedChequeState:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Cheque SET Status = 1, ReturnedDate = NULL WHERE Id = {record.ChequeId}");
                    break;
                case IntegrityCorruption.PlaceholderRelinked:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Payment SET ChqeueId = {record.ChequeId} WHERE Id = {record.PaymentId}");
                    break;
            }
            Context.ChangeTracker.Clear();
        }

        public async Task CorruptJournalAsync(IntegrityRecord record, JournalCorruption corruption)
        {
            var secondary = await AddSecondaryPaymentAndChequeAsync(record);
            switch (corruption)
            {
                case JournalCorruption.Missing:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE ChequeSettlementJournal SET IsDeleted = 1 WHERE Id = {record.JournalId!.Value}");
                    break;
                case JournalCorruption.WrongPayment:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE ChequeSettlementJournal SET PaymentId = {secondary.PaymentId} WHERE Id = {record.JournalId!.Value}");
                    break;
                case JournalCorruption.WrongCheque:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE ChequeSettlementJournal SET ChequeId = {secondary.ChequeId} WHERE Id = {record.JournalId!.Value}");
                    break;
                case JournalCorruption.WrongAmount:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE ChequeSettlementJournal SET Amount = Amount + 1 WHERE Id = {record.JournalId!.Value}");
                    break;
                case JournalCorruption.WrongAccount:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE ChequeSettlementJournal SET BankAccountId = {record.OtherAccountId} WHERE Id = {record.JournalId!.Value}");
                    break;
                case JournalCorruption.WrongDate:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE ChequeSettlementJournal SET SettlementDate = {record.SettlementDate.AddDays(1)} WHERE Id = {record.JournalId!.Value}");
                    break;
            }
            Context.ChangeTracker.Clear();
        }

        public async Task CorruptCurrentFactAsync(IntegrityRecord record, CurrentFactCorruption corruption)
        {
            switch (corruption)
            {
                case CurrentFactCorruption.PaymentAmount:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Payment SET Amount = Amount + 1 WHERE Id = {record.PaymentId}");
                    break;
                case CurrentFactCorruption.ChequeAmount:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Cheque SET Amount = Amount + 1 WHERE Id = {record.ChequeId}");
                    break;
                case CurrentFactCorruption.SettlementDate:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Cheque SET DateOfCollect = {record.SettlementDate.AddDays(1)} WHERE Id = {record.ChequeId}");
                    break;
                case CurrentFactCorruption.BankAccount:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Cheque SET BankAccountsId = {record.OtherAccountId} WHERE Id = {record.ChequeId}");
                    break;
                case CurrentFactCorruption.ReturnReason:
                    var changedReason = "A different bank return reason.";
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Cheque SET ReturnReason = {changedReason} WHERE Id = {record.ChequeId}");
                    break;
            }
            Context.ChangeTracker.Clear();
        }

        public async Task AddUnexpectedJournalAsync(IntegrityRecord record)
        {
            Context.ChequeSettlementJournals.Add(TestDataBuilder.Audit(new ChequeSettlementJournal
            {
                PaymentId = record.PaymentId,
                ChequeId = record.ChequeId,
                BankAccountId = record.AccountId,
                Amount = record.Amount,
                SettlementDate = record.SettlementDate,
                SettlementType = ChequeSettlementType.Clearance
            }));
            await Context.SaveChangesAsync();
            Context.ChangeTracker.Clear();
        }

        public async Task CorruptExecutionAsync(IntegrityRecord record, ExecutionCorruption corruption)
        {
            switch (corruption)
            {
                case ExecutionCorruption.CaseStatus:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE FinancialReconciliationCase SET Status = 2 WHERE Id = {record.CaseId}");
                    break;
                case ExecutionCorruption.Decision:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE FinancialReconciliationCase SET ProposedDecision = 2 WHERE Id = {record.CaseId}");
                    break;
                case ExecutionCorruption.Amount:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE FinancialReconciliationExecution SET Amount = Amount + 1 WHERE Id = {record.ExecutionId}");
                    break;
                case ExecutionCorruption.Relationship:
                {
                    var secondary = await AddSecondaryPaymentAndChequeAsync(record);
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE FinancialReconciliationExecution SET PaymentId = {secondary.PaymentId} WHERE Id = {record.ExecutionId}");
                    break;
                }
                case ExecutionCorruption.Duplicate:
                    await Context.Database.ExecuteSqlRawAsync(
                        "DROP INDEX IX_FinancialReconciliationExecution_FinancialReconciliationCaseId");
                    var original = await Context.FinancialReconciliationExecutions.AsNoTracking()
                        .SingleAsync(item => item.Id == record.ExecutionId);
                    Context.FinancialReconciliationExecutions.Add(TestDataBuilder.Audit(
                        new FinancialReconciliationExecution
                        {
                            FinancialReconciliationCaseId = original.FinancialReconciliationCaseId,
                            PaymentId = original.PaymentId,
                            ChequeId = original.ChequeId,
                            BankAccountId = original.BankAccountId,
                            Decision = original.Decision,
                            FinancialOutcome = original.FinancialOutcome,
                            Amount = original.Amount,
                            ConfirmedSettlementDate = original.ConfirmedSettlementDate,
                            ConfirmedReturnDate = original.ConfirmedReturnDate,
                            ConfirmedReturnReason = original.ConfirmedReturnReason,
                            PaymentStateBefore = original.PaymentStateBefore,
                            PaymentStateAfter = original.PaymentStateAfter,
                            ChequeStatusBefore = original.ChequeStatusBefore,
                            ChequeStatusAfter = original.ChequeStatusAfter,
                            BankBalanceBefore = original.BankBalanceBefore,
                            BankBalanceAfter = original.BankBalanceAfter,
                            ExecutedDate = original.ExecutedDate,
                            ExecutedByUser = original.ExecutedByUser
                        }));
                    await Context.SaveChangesAsync();
                    break;
                case ExecutionCorruption.WorkflowGeneration:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Payment SET WorkflowGeneration = 2 WHERE Id = {record.PaymentId}");
                    break;
                case ExecutionCorruption.BalanceArithmetic:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE FinancialReconciliationExecution SET BankBalanceAfter = BankBalanceAfter + 1 WHERE Id = {record.ExecutionId}");
                    break;
            }
            Context.ChangeTracker.Clear();
        }

        private async Task<(int PaymentId, int ChequeId)> AddSecondaryPaymentAndChequeAsync(IntegrityRecord record)
        {
            var contractId = await Context.Payments.AsNoTracking().Where(item => item.Id == record.PaymentId)
                .Select(item => item.ContractId).SingleAsync();
            var cheque = TestDataBuilder.Audit(new Cheque
            {
                ChequeNo = $"SECOND-{Guid.NewGuid():N}",
                BankName = "Other Bank",
                Amount = record.Amount,
                ReceivedDate = new DateTime(2026, 2, 1),
                DateInsideAccount = new DateTime(2026, 3, 1),
                Status = ChequeStatus.SentToBank,
                BankAccountsId = record.AccountId,
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                BankStateAtt = string.Empty,
                ReturnReason = string.Empty
            });
            var payment = TestDataBuilder.Audit(new PaymentEntity
            {
                ContractId = contractId,
                Amount = record.Amount,
                Date = new DateTime(2026, 7, 1),
                Type = PaymentType.RentPayment,
                TypeOfPayment = TypeOfPayment.Cheque,
                State = State.PendingPayment,
                Chqeue = cheque,
                Notes = string.Empty
            });
            Context.Payments.Add(payment);
            await Context.SaveChangesAsync();
            Context.ChangeTracker.Clear();
            return (payment.Id, cheque.Id);
        }

        public async Task<string> SnapshotAsync(IntegrityRecord record)
        {
            var payment = await Context.Payments.AsNoTracking().Where(item => item.Id == record.PaymentId)
                .Select(item => $"P:{item.State}:{item.ChqeueId}:{item.WorkflowGeneration}:{item.Version}:{item.UpdatedDate}").SingleAsync();
            var cheque = await Context.Cheques.AsNoTracking().Where(item => item.Id == record.ChequeId)
                .Select(item => $"C:{item.Status}:{item.DateOfCollect}:{item.ReturnedDate}:{item.Version}:{item.UpdatedDate}").SingleAsync();
            var account = await Context.BankAccounts.AsNoTracking().Where(item => item.Id == record.AccountId)
                .Select(item => $"A:{item.AccountValue}:{item.Version}:{item.UpdatedDate}").SingleAsync();
            var reconciliationCase = await Context.FinancialReconciliationCases.AsNoTracking()
                .Where(item => item.Id == record.CaseId)
                .Select(item => $"R:{item.Status}:{item.Version}:{item.UpdatedDate}").SingleAsync();
            var execution = await Context.FinancialReconciliationExecutions.AsNoTracking()
                .Where(item => item.Id == record.ExecutionId)
                .Select(item => $"E:{item.FinancialOutcome}:{item.Amount}:{item.UpdatedDate}").SingleAsync();
            var journals = await Context.ChequeSettlementJournals.AsNoTracking()
                .Where(item => item.PaymentId == record.PaymentId || item.ChequeId == record.ChequeId)
                .OrderBy(item => item.Id)
                .Select(item => $"J:{item.Id}:{item.Amount}:{item.IsDeleted}:{item.Version}:{item.UpdatedDate}")
                .ToListAsync();
            return string.Join('|', new[] { payment, cheque, account, reconciliationCase, execution }
                .Concat(journals));
        }

        public async Task<string> SnapshotAllAsync()
        {
            var payments = await Context.Payments.AsNoTracking().OrderBy(item => item.Id)
                .Select(item => $"P:{item.Id}:{item.State}:{item.Amount}:{item.ChqeueId}:{item.WorkflowGeneration}:{item.Version}:{item.UpdatedDate}").ToListAsync();
            var cheques = await Context.Cheques.AsNoTracking().OrderBy(item => item.Id)
                .Select(item => $"C:{item.Id}:{item.Status}:{item.Amount}:{item.Version}:{item.UpdatedDate}").ToListAsync();
            var accounts = await Context.BankAccounts.AsNoTracking().OrderBy(item => item.Id)
                .Select(item => $"A:{item.Id}:{item.AccountValue}:{item.Version}:{item.UpdatedDate}").ToListAsync();
            var cases = await Context.FinancialReconciliationCases.AsNoTracking().OrderBy(item => item.Id)
                .Select(item => $"R:{item.Id}:{item.Status}:{item.Version}:{item.UpdatedDate}").ToListAsync();
            var executions = await Context.FinancialReconciliationExecutions.AsNoTracking().OrderBy(item => item.Id)
                .Select(item => $"E:{item.Id}:{item.Amount}:{item.UpdatedDate}").ToListAsync();
            var journals = await Context.ChequeSettlementJournals.AsNoTracking().OrderBy(item => item.Id)
                .Select(item => $"J:{item.Id}:{item.Amount}:{item.Version}:{item.UpdatedDate}").ToListAsync();
            return string.Join('|', payments.Concat(cheques).Concat(accounts).Concat(cases).Concat(executions).Concat(journals));
        }

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }

    private sealed record IntegrityRecord(
        int ExecutionId,
        int CaseId,
        int PaymentId,
        int ChequeId,
        int AccountId,
        int OtherAccountId,
        int? JournalId,
        decimal Amount,
        DateTime SettlementDate);

    private sealed class ForcedEvaluator(FinancialCollectionStatus status)
        : IPaymentFinancialCollectionEvaluator
    {
        public FinancialCollectionEvaluation Evaluate(PaymentFinancialCollectionEvidence evidence) =>
            new(evidence.Payment.Id, status, "FORCED_TEST_STATUS", "Forced evaluator disagreement.");

        public Task<IReadOnlyDictionary<int, FinancialCollectionEvaluation>> EvaluateManyAsync(
            IReadOnlyCollection<int> paymentIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<int, FinancialCollectionEvaluation>>(
                paymentIds.ToDictionary(id => id,
                    id => new FinancialCollectionEvaluation(id, status, "FORCED_TEST_STATUS", "Forced evaluator disagreement.")));
    }

    private sealed class TestCurrentUser(bool authenticated, string role = "") : ICurrentUser
    {
        public string UserId => authenticated ? TestDataBuilder.AuditUserId : string.Empty;
        public string UserName => "Integrity Test";
        public bool IsAuthenticated => authenticated;
        public bool IsInRole(string expectedRole) => authenticated && role == expectedRole;
    }

    private sealed class CommandCounterInterceptor : DbCommandInterceptor
    {
        public int Count { get; private set; }
        public void Reset() => Count = 0;
        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result)
        {
            Count++;
            return base.ReaderExecuting(command, eventData, result);
        }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Count++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
