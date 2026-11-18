using System.Net;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Options;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FinancialReconciliation;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Tests.Integration.FinancialReconciliation;

public sealed class FinancialReconciliationExecutionTests
{
    [Theory]
    [InlineData(ExecutionKind.AlreadyPosted)]
    [InlineData(ExecutionKind.PostNow)]
    [InlineData(ExecutionKind.Returned)]
    [InlineData(ExecutionKind.Placeholder)]
    public async Task ApprovedTypedDecision_ExecutesExactOutcome_AndEvaluatorRecognizesIt(
        ExecutionKind kind)
    {
        await using var scenario = await Scenario.CreateAsync(kind);
        var approved = await scenario.ApproveAsync();
        var preview = await scenario.Executor.GetPreviewAsync(approved.Id, "Executor");

        Assert.NotNull(preview);
        Assert.True(preview!.CanExecute, preview.BlockReason);
        var result = await scenario.Executor.ExecuteAsync(Confirmed(preview));

        Assert.True(result.Succeeded, result.Error);
        scenario.Context.ChangeTracker.Clear();
        var payment = await scenario.Context.Payments.AsNoTracking()
            .Include(item => item.Chqeue).SingleAsync(item => item.Id == scenario.PaymentId);
        var item = await scenario.Context.FinancialReconciliationCases.AsNoTracking()
            .Include(record => record.Execution).SingleAsync(record => record.Id == approved.Id);
        var execution = Assert.IsType<FinancialReconciliationExecution>(item.Execution);
        var evaluation = (await scenario.Evaluator.EvaluateManyAsync([scenario.PaymentId]))[scenario.PaymentId];
        Assert.Equal(FinancialReconciliationCaseStatus.Executed, item.Status);
        Assert.Null(payment.WorkflowGeneration);
        Assert.Equal(scenario.Amount, execution.Amount);
        Assert.Equal(scenario.ChequeId, execution.ChequeId);
        var workspace = await new FinancialReconciliationService(scenario.Context, scenario.Evaluator)
            .GetIndexAsync(new FinancialReconciliationQuery(), "Admin");
        Assert.DoesNotContain(workspace.Records, record => record.PaymentId == scenario.PaymentId);

        switch (kind)
        {
            case ExecutionKind.AlreadyPosted:
                Assert.Equal(FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted,
                    execution.FinancialOutcome);
                Assert.Equal(State.ClearPayment, payment.State);
                Assert.Equal(ChequeStatus.Withdrawn, payment.Chqeue.Status);
                Assert.Equal(scenario.SettlementDate, payment.Chqeue.DateOfCollect);
                Assert.Equal(scenario.OriginalBalance, await scenario.BalanceAsync());
                Assert.Empty(await scenario.Context.ChequeSettlementJournals.ToListAsync());
                Assert.Equal(FinancialCollectionStatus.Collected, evaluation.Status);
                Assert.Equal(scenario.SettlementDate, evaluation.CollectionDate);
                break;
            case ExecutionKind.PostNow:
                Assert.Equal(FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation,
                    execution.FinancialOutcome);
                Assert.Equal(State.ClearPayment, payment.State);
                Assert.Equal(ChequeStatus.Withdrawn, payment.Chqeue.Status);
                Assert.Equal(scenario.OriginalBalance + scenario.Amount, await scenario.BalanceAsync());
                var journal = await scenario.Context.ChequeSettlementJournals.AsNoTracking().SingleAsync();
                Assert.Equal(journal.Id, execution.SettlementJournalId);
                Assert.Equal(scenario.AccountId, journal.BankAccountId);
                Assert.Equal(scenario.SettlementDate, journal.SettlementDate);
                Assert.Equal(scenario.OriginalBalance, execution.BankBalanceBefore);
                Assert.Equal(scenario.OriginalBalance + scenario.Amount, execution.BankBalanceAfter);
                Assert.Equal(FinancialCollectionStatus.Collected, evaluation.Status);
                break;
            case ExecutionKind.Returned:
                Assert.Equal(FinancialReconciliationOutcome.ConfirmedReturned, execution.FinancialOutcome);
                Assert.Equal(State.BouncePayment, payment.State);
                Assert.Equal(ChequeStatus.Returned, payment.Chqeue.Status);
                Assert.Equal(scenario.ReturnDate, payment.Chqeue.ReturnedDate);
                Assert.Equal(scenario.ReturnReason, payment.Chqeue.ReturnReason);
                Assert.Equal(scenario.OriginalBalance, await scenario.BalanceAsync());
                Assert.Empty(await scenario.Context.ChequeSettlementJournals.ToListAsync());
                Assert.Equal(FinancialCollectionStatus.Returned, evaluation.Status);
                break;
            case ExecutionKind.Placeholder:
                Assert.Equal(FinancialReconciliationOutcome.PlaceholderRemovedNoCollection,
                    execution.FinancialOutcome);
                Assert.Equal(State.PendingPayment, payment.State);
                Assert.Equal(TypeOfPayment.Cheque, payment.TypeOfPayment);
                Assert.Null(payment.ChqeueId);
                Assert.Null(payment.Chqeue);
                Assert.NotNull(await scenario.Context.Cheques.AsNoTracking()
                    .SingleOrDefaultAsync(cheque => cheque.Id == scenario.ChequeId));
                Assert.Equal(scenario.OriginalBalance, await scenario.BalanceAsync());
                Assert.Empty(await scenario.Context.ChequeSettlementJournals.ToListAsync());
                Assert.Equal(FinancialCollectionStatus.Outstanding, evaluation.Status);
                break;
        }
    }

    [Fact]
    public async Task DuplicateExecution_IsFinanciallyIdempotent()
    {
        await using var scenario = await Scenario.CreateAsync(ExecutionKind.PostNow);
        var approved = await scenario.ApproveAsync();
        var preview = (await scenario.Executor.GetPreviewAsync(approved.Id, "Executor"))!;
        var form = Confirmed(preview);

        Assert.True((await scenario.Executor.ExecuteAsync(form)).Succeeded);
        var second = await scenario.Executor.ExecuteAsync(form);

        Assert.Equal(FinancialReconciliationExecutionOperationStatus.AlreadyExecuted, second.Status);
        Assert.Equal(scenario.OriginalBalance + scenario.Amount, await scenario.BalanceAsync());
        Assert.Single(await scenario.Context.ChequeSettlementJournals.AsNoTracking().ToListAsync());
        Assert.Single(await scenario.Context.FinancialReconciliationExecutions.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task ConcurrentExecutionRequests_CommitExactlyOnePosting()
    {
        await using var source = await Scenario.CreateAsync(ExecutionKind.PostNow);
        var approved = await source.ApproveAsync();
        var path = Path.Combine(Path.GetTempPath(), $"reconciliation-execute-{Guid.NewGuid():N}.db");
        try
        {
            await source.BackupToAsync(path);
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite($"Data Source={path};Foreign Keys=True;Default Timeout=10")
                .Options;
            await using var firstContext = new AppDbContext(options, new TestCurrentUser("execution-admin-executor"));
            await using var secondContext = new AppDbContext(options, new TestCurrentUser("execution-admin-executor"));
            var firstService = new FinancialReconciliationExecutionService(
                firstContext, new PaymentFinancialCollectionEvaluator(firstContext),
                new TestCurrentUser("execution-admin-executor"));
            var secondService = new FinancialReconciliationExecutionService(
                secondContext, new PaymentFinancialCollectionEvaluator(secondContext),
                new TestCurrentUser("execution-admin-executor"));
            var firstPreview = (await firstService.GetPreviewAsync(approved.Id, "First"))!;
            var secondPreview = (await secondService.GetPreviewAsync(approved.Id, "Second"))!;

            var results = await Task.WhenAll(
                firstService.ExecuteAsync(Confirmed(firstPreview)),
                secondService.ExecuteAsync(Confirmed(secondPreview)));

            Assert.Single(results, result => result.Succeeded);
            Assert.Single(results, result => !result.Succeeded);
            await using var verify = new AppDbContext(options);
            Assert.Single(await verify.FinancialReconciliationExecutions.AsNoTracking().ToListAsync());
            Assert.Single(await verify.ChequeSettlementJournals.AsNoTracking().ToListAsync());
            Assert.Equal(source.OriginalBalance + source.Amount,
                await verify.BankAccounts.AsNoTracking().Where(item => item.Id == source.AccountId)
                    .Select(item => item.AccountValue).SingleAsync());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var file in new[] { path, $"{path}-shm", $"{path}-wal" })
                if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
        }
    }

    [Theory]
    [InlineData(MalformedExecution.Amount)]
    [InlineData(MalformedExecution.CaseStatus)]
    [InlineData(MalformedExecution.WorkflowGeneration)]
    public async Task MalformedOrV2ExecutionEvidence_RemainsReviewRequired(MalformedExecution malformed)
    {
        await using var scenario = await Scenario.CreateAsync(ExecutionKind.AlreadyPosted);
        var approved = await scenario.ApproveAsync();
        var preview = (await scenario.Executor.GetPreviewAsync(approved.Id, "Executor"))!;
        Assert.True((await scenario.Executor.ExecuteAsync(Confirmed(preview))).Succeeded);
        scenario.Context.ChangeTracker.Clear();
        switch (malformed)
        {
            case MalformedExecution.Amount:
                await scenario.Context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE FinancialReconciliationExecution SET Amount = Amount + 1 WHERE FinancialReconciliationCaseId = {approved.Id}");
                break;
            case MalformedExecution.CaseStatus:
                await scenario.Context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE FinancialReconciliationCase SET Status = 2 WHERE Id = {approved.Id}");
                break;
            case MalformedExecution.WorkflowGeneration:
                await scenario.Context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Payment SET WorkflowGeneration = 2 WHERE Id = {scenario.PaymentId}");
                break;
        }
        scenario.Context.ChangeTracker.Clear();

        var evaluation = (await scenario.Evaluator.EvaluateManyAsync([scenario.PaymentId]))[scenario.PaymentId];

        Assert.Equal(FinancialCollectionStatus.ReviewRequired, evaluation.Status);
    }

    [Theory]
    [InlineData(FinancialReconciliationDecision.ConfirmCurrentStateIsCorrect)]
    [InlineData(FinancialReconciliationDecision.RequiresFurtherEvidence)]
    [InlineData(FinancialReconciliationDecision.RejectReconciliation)]
    public async Task NonExecutableApprovedDecision_NeverMutatesFinancialRecords(
        FinancialReconciliationDecision decision)
    {
        await using var scenario = await Scenario.CreateAsync(ExecutionKind.NonExecutable);
        var approved = await scenario.ApproveAsync();
        if (decision != FinancialReconciliationDecision.ConfirmCurrentStateIsCorrect)
        {
            await scenario.Context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE FinancialReconciliationCase SET ProposedDecision = {(int)decision} WHERE Id = {approved.Id}");
            scenario.Context.ChangeTracker.Clear();
        }
        var before = await scenario.FinancialSnapshotAsync();
        var preview = (await scenario.Executor.GetPreviewAsync(approved.Id, "Executor"))!;

        var result = await scenario.Executor.ExecuteAsync(Confirmed(preview));

        Assert.False(preview.CanExecute);
        Assert.Contains("no automatic", preview.BlockReason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(FinancialReconciliationExecutionOperationStatus.NonExecutableDecision, result.Status);
        Assert.Equal(before, await scenario.FinancialSnapshotAsync());
        Assert.Empty(await scenario.Context.FinancialReconciliationExecutions.ToListAsync());
    }

    [Theory]
    [InlineData(StaleMutation.PaymentState)]
    [InlineData(StaleMutation.ChequeStatus)]
    [InlineData(StaleMutation.PaymentAmount)]
    [InlineData(StaleMutation.ChequeAmount)]
    [InlineData(StaleMutation.Relationship)]
    [InlineData(StaleMutation.SettlementJournal)]
    [InlineData(StaleMutation.WorkflowGeneration)]
    [InlineData(StaleMutation.AccountInactive)]
    public async Task ExecutionBlocksEveryImportantPostApprovalChange(StaleMutation mutation)
    {
        await using var scenario = await Scenario.CreateAsync(ExecutionKind.PostNow);
        var approved = await scenario.ApproveAsync();
        var preview = (await scenario.Executor.GetPreviewAsync(approved.Id, "Executor"))!;
        await scenario.ApplyStaleMutationAsync(mutation);
        scenario.Context.ChangeTracker.Clear();
        var postMutation = await scenario.FinancialSnapshotAsync();

        var result = await scenario.Executor.ExecuteAsync(Confirmed(preview));

        Assert.False(result.Succeeded);
        Assert.Equal(postMutation, await scenario.FinancialSnapshotAsync());
        Assert.Empty(await scenario.Context.FinancialReconciliationExecutions.AsNoTracking().ToListAsync());
    }

    [Theory]
    [InlineData(VersionMutation.Case)]
    [InlineData(VersionMutation.Payment)]
    [InlineData(VersionMutation.Cheque)]
    [InlineData(VersionMutation.BankAccount)]
    public async Task StalePreviewVersions_BlockExecutionWithoutPartialMutation(VersionMutation mutation)
    {
        await using var scenario = await Scenario.CreateAsync(ExecutionKind.PostNow);
        var approved = await scenario.ApproveAsync();
        var preview = (await scenario.Executor.GetPreviewAsync(approved.Id, "Executor"))!;
        await scenario.ChangeVersionAsync(mutation, approved.Id);
        scenario.Context.ChangeTracker.Clear();
        var before = await scenario.FinancialSnapshotAsync();

        var result = await scenario.Executor.ExecuteAsync(Confirmed(preview));

        Assert.Equal(FinancialReconciliationExecutionOperationStatus.ConcurrencyConflict, result.Status);
        Assert.Equal(before, await scenario.FinancialSnapshotAsync());
        Assert.Empty(await scenario.Context.FinancialReconciliationExecutions.ToListAsync());
    }

    [Theory]
    [InlineData(ExecutionKind.AlreadyPosted)]
    [InlineData(ExecutionKind.PostNow)]
    [InlineData(ExecutionKind.Returned)]
    [InlineData(ExecutionKind.Placeholder)]
    public async Task ForcedPersistenceFailure_RollsBackEveryExecutionType(ExecutionKind kind)
    {
        var failure = new FailingSaveChangesInterceptor();
        await using var scenario = await Scenario.CreateAsync(kind, failure);
        var approved = await scenario.ApproveAsync();
        var preview = (await scenario.Executor.GetPreviewAsync(approved.Id, "Executor"))!;
        var before = await scenario.FinancialSnapshotAsync();
        failure.FailOnNextSave();

        await Assert.ThrowsAsync<TestPersistenceException>(() =>
            scenario.Executor.ExecuteAsync(Confirmed(preview)));

        scenario.Context.ChangeTracker.Clear();
        Assert.Equal(before, await scenario.FinancialSnapshotAsync());
        Assert.Empty(await scenario.Context.FinancialReconciliationExecutions.ToListAsync());
        Assert.Equal(FinancialReconciliationCaseStatus.Approved,
            (await scenario.Context.FinancialReconciliationCases.AsNoTracking()
                .SingleAsync(item => item.Id == approved.Id)).Status);
    }

    [Fact]
    public async Task ReturnWithPriorPostingEvidence_IsBlockedWithoutAutomaticDebit()
    {
        await using var scenario = await Scenario.CreateAsync(ExecutionKind.Returned);
        var approved = await scenario.ApproveAsync();
        scenario.Context.ChequeSettlementJournals.Add(TestDataBuilder.Audit(new ChequeSettlementJournal
        {
            PaymentId = scenario.PaymentId,
            ChequeId = scenario.ChequeId,
            BankAccountId = scenario.AccountId,
            Amount = scenario.Amount,
            SettlementDate = scenario.SettlementDate,
            SettlementType = ChequeSettlementType.Clearance
        }));
        await scenario.Context.SaveChangesAsync();
        scenario.Context.ChangeTracker.Clear();
        var balance = await scenario.BalanceAsync();

        var preview = (await scenario.Executor.GetPreviewAsync(approved.Id, "Executor"))!;

        Assert.False(preview.CanExecute);
        Assert.Contains("reversal", preview.BlockReason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(balance, await scenario.BalanceAsync());
        Assert.Empty(await scenario.Context.FinancialReconciliationExecutions.ToListAsync());
    }

    [Fact]
    public async Task PlaceholderWithAnotherFinancialOwner_IsBlockedAndOriginalChequePreserved()
    {
        await using var scenario = await Scenario.CreateAsync(ExecutionKind.Placeholder);
        var approved = await scenario.ApproveAsync();
        // Simulate pre-Fix-B historical corruption. Normal SaveChanges now rejects
        // this cross-owner relationship before reconciliation is reached.
        await scenario.Context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Deposit
                (Version, DepositType, CashId, ChequeWithOutDateId, ChequeId,
                 InsideAccount, Reforms, CreateDate, UpdatedDate, IsDeleted,
                 CreatedByUser, UpdatedByUser)
            VALUES
                ({Guid.NewGuid()}, {(int)DepositType.Cheque}, NULL, NULL, {scenario.ChequeId},
                 0, 0, {DateTime.Now}, NULL, 0,
                 {TestDataBuilder.AuditUserId}, {TestDataBuilder.AuditUserId})
            """);
        scenario.Context.ChangeTracker.Clear();

        var preview = (await scenario.Executor.GetPreviewAsync(approved.Id, "Executor"))!;

        Assert.False(preview.CanExecute);
        Assert.Contains("owner", preview.BlockReason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(scenario.ChequeId,
            (await scenario.Context.Payments.AsNoTracking().SingleAsync(item => item.Id == scenario.PaymentId)).ChqeueId);
        Assert.Empty(await scenario.Context.FinancialReconciliationExecutions.ToListAsync());
    }

    [Fact]
    public async Task ExecutedCase_RemainsReadOnlyVisibleInHistory_AndHasNoFurtherAction()
    {
        await using var scenario = await Scenario.CreateAsync(ExecutionKind.AlreadyPosted);
        var approved = await scenario.ApproveAsync();
        var preview = (await scenario.Executor.GetPreviewAsync(approved.Id, "Executor"))!;
        Assert.True((await scenario.Executor.ExecuteAsync(Confirmed(preview))).Succeeded);
        scenario.Context.ChangeTracker.Clear();

        var details = await scenario.Creator.GetDetailsAsync(approved.Id, "Admin");
        var history = await scenario.Executor.GetHistoryAsync("Admin");

        Assert.NotNull(details!.Execution);
        Assert.Equal(FinancialReconciliationCaseStatus.Executed, details.Status);
        Assert.False(details.CanReviewExecution);
        var row = Assert.Single(history.Records, record => record.CaseId == approved.Id);
        Assert.Equal(FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted, row.Outcome);

        var execution = await scenario.Context.FinancialReconciliationExecutions.AsNoTracking().SingleAsync();
        scenario.Context.FinancialReconciliationExecutions.Attach(execution);
        execution.ConfirmedReturnReason = "Attempted edit";
        await Assert.ThrowsAsync<InvalidOperationException>(() => scenario.Context.SaveChangesAsync());
    }

    [Theory]
    [InlineData(null, null, HttpStatusCode.Unauthorized)]
    [InlineData("owner-execution", ApplicationRoles.Owner, HttpStatusCode.Forbidden)]
    [InlineData("employee-execution", ApplicationRoles.Employee, HttpStatusCode.Forbidden)]
    public async Task ExecutionPreviewPostAndHistory_BlockUnauthorizedUsers(
        string? userId,
        string? role,
        HttpStatusCode expected)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = userId == null
            ? factory.CreateUnauthenticatedClient()
            : factory.CreateAuthenticatedClient(userId, role!);

        Assert.Equal(expected, (await client.GetAsync("/FinancialReconciliation/Cases/1/Execution")).StatusCode);
        Assert.Equal(expected, (await client.PostAsync("/FinancialReconciliation/Cases/1/Execute", null)).StatusCode);
        Assert.Equal(expected, (await client.GetAsync("/FinancialReconciliation/History")).StatusCode);
    }

    private static FinancialReconciliationExecutionForm Confirmed(
        FinancialReconciliationExecutionPreviewViewModel preview)
    {
        preview.Form.ConfirmExecution = true;
        return preview.Form;
    }

    public enum ExecutionKind { AlreadyPosted, PostNow, Returned, Placeholder, NonExecutable }
    public enum StaleMutation
    {
        PaymentState, ChequeStatus, PaymentAmount, ChequeAmount, Relationship,
        SettlementJournal, WorkflowGeneration, AccountInactive
    }
    public enum VersionMutation { Case, Payment, Cheque, BankAccount }
    public enum MalformedExecution { Amount, CaseStatus, WorkflowGeneration }

    private sealed class Scenario : IAsyncDisposable
    {
        private Scenario(SqliteTestDatabase database, ExecutionKind kind, FakeFileStorageService storage)
        {
            Database = database;
            Kind = kind;
            Storage = storage;
            Evaluator = new PaymentFinancialCollectionEvaluator(Context);
            Creator = CaseService(Admin1);
            Reviewer = CaseService(Admin2);
            Executor = new FinancialReconciliationExecutionService(
                Context, Evaluator, new TestCurrentUser(Admin3));
        }

        private SqliteTestDatabase Database { get; }
        private ExecutionKind Kind { get; }
        private FakeFileStorageService Storage { get; }
        public AppDbContext Context => Database.Context;
        public PaymentFinancialCollectionEvaluator Evaluator { get; }
        public FinancialReconciliationCaseService Creator { get; }
        private FinancialReconciliationCaseService Reviewer { get; }
        public FinancialReconciliationExecutionService Executor { get; }
        public int PaymentId { get; private set; }
        public int ChequeId { get; private set; }
        public int AccountId { get; private set; }
        public decimal OriginalBalance { get; private set; }
        public decimal Amount => 1_000m;
        public DateTime SettlementDate => new(2026, 3, 5);
        public DateTime ReturnDate => new(2026, 3, 6);
        public string ReturnReason => "Returned by the issuing bank after review.";
        private const string Admin1 = "execution-admin-creator";
        private const string Admin2 = "execution-admin-approver";
        private const string Admin3 = "execution-admin-executor";

        public static async Task<Scenario> CreateAsync(
            ExecutionKind kind,
            params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] interceptors)
        {
            var database = await SqliteTestDatabase.CreateAsync(interceptors);
            var scenario = new Scenario(database, kind, new FakeFileStorageService());
            await scenario.SeedAsync();
            return scenario;
        }

        public async Task<FinancialReconciliationCase> ApproveAsync()
        {
            var created = await Creator.CreateAsync(PaymentId);
            Assert.True(created.Succeeded, created.Error);
            var item = await CurrentCaseAsync(created.CaseId!.Value);
            var decision = Kind switch
            {
                ExecutionKind.AlreadyPosted => FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted,
                ExecutionKind.PostNow => FinancialReconciliationDecision.ConfirmClearanceRequiresPosting,
                ExecutionKind.Returned => FinancialReconciliationDecision.ConfirmChequeReturned,
                ExecutionKind.Placeholder => FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists,
                _ => FinancialReconciliationDecision.ConfirmCurrentStateIsCorrect
            };
            var posting = Kind switch
            {
                ExecutionKind.AlreadyPosted => FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted,
                ExecutionKind.PostNow => FinancialReconciliationPostingKnowledge.ConfirmedNotPosted,
                _ => FinancialReconciliationPostingKnowledge.NotApplicable
            };
            var updated = await Creator.UpdateDecisionAsync(new FinancialReconciliationDecisionForm
            {
                CaseId = item.Id,
                Version = item.Version,
                IssueType = item.IssueType,
                ProposedDecision = decision,
                PostingKnowledge = posting,
                ProposedBankAccountId = Kind is ExecutionKind.AlreadyPosted or ExecutionKind.PostNow
                    ? AccountId
                    : null,
                ProposedSettlementDate = Kind is ExecutionKind.AlreadyPosted or ExecutionKind.PostNow
                    ? SettlementDate
                    : null,
                ProposedReturnDate = Kind == ExecutionKind.Returned ? ReturnDate : null,
                ProposedReturnReason = Kind == ExecutionKind.Returned ? ReturnReason : string.Empty,
                Notes = "The approved evidence and historical records support this typed reconciliation decision."
            });
            Assert.True(updated.Succeeded, updated.Error);
            item = await CurrentCaseAsync(item.Id);
            var evidenceType = Kind == ExecutionKind.Returned
                ? FinancialReconciliationEvidenceType.ReturnDocument
                : Kind == ExecutionKind.Placeholder
                    ? FinancialReconciliationEvidenceType.AccountantConfirmation
                    : FinancialReconciliationEvidenceType.BankStatement;
            Assert.True((await Creator.AddEvidenceAsync(new FinancialReconciliationEvidenceUploadForm
            {
                CaseId = item.Id,
                Version = item.Version,
                EvidenceType = evidenceType,
                File = Pdf($"execution-{Kind}.pdf"),
                Notes = "Approved supporting evidence."
            })).Succeeded);
            item = await CurrentCaseAsync(item.Id);
            var submitted = await Creator.SubmitAsync(new FinancialReconciliationTransitionForm
                { CaseId = item.Id, Version = item.Version });
            Assert.True(submitted.Succeeded, submitted.Error);
            item = await CurrentCaseAsync(item.Id);
            var approved = await Reviewer.ApproveAsync(new FinancialReconciliationTransitionForm
                { CaseId = item.Id, Version = item.Version });
            Assert.True(approved.Succeeded, approved.Error);
            return await CurrentCaseAsync(item.Id);
        }

        public Task<decimal> BalanceAsync() => Context.BankAccounts.AsNoTracking()
            .Where(item => item.Id == AccountId).Select(item => item.AccountValue).SingleAsync();

        public async Task<string> FinancialSnapshotAsync()
        {
            var payment = await Context.Payments.AsNoTracking().Where(item => item.Id == PaymentId)
                .Select(item => $"P:{item.State}:{item.Amount}:{item.ChqeueId}:{item.WorkflowGeneration}:{item.Version}:{item.UpdatedDate}").SingleAsync();
            var cheque = await Context.Cheques.AsNoTracking().Where(item => item.Id == ChequeId)
                .Select(item => $"C:{item.Status}:{item.Amount}:{item.DateInsideAccount}:{item.DateOfCollect}:{item.ReturnedDate}:{item.ReturnReason}:{item.BankAccountsId}:{item.Version}:{item.UpdatedDate}").SingleAsync();
            var account = await Context.BankAccounts.AsNoTracking().Where(item => item.Id == AccountId)
                .Select(item => $"A:{item.AccountValue}:{item.IsDeleted}:{item.Version}:{item.UpdatedDate}").SingleAsync();
            var journals = await Context.ChequeSettlementJournals.AsNoTracking().OrderBy(item => item.Id)
                .Select(item => $"J:{item.Id}:{item.PaymentId}:{item.ChequeId}:{item.BankAccountId}:{item.Amount}:{item.Version}").ToListAsync();
            return string.Join('|', new[] { payment, cheque, account }.Concat(journals));
        }

        public async Task BackupToAsync(string path)
        {
            await using var destination = new SqliteConnection($"Data Source={path}");
            await destination.OpenAsync();
            Database.Connection.BackupDatabase(destination);
        }

        public async Task ApplyStaleMutationAsync(StaleMutation mutation)
        {
            switch (mutation)
            {
                case StaleMutation.PaymentState:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Payment SET State = 0 WHERE Id = {PaymentId}");
                    break;
                case StaleMutation.ChequeStatus:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Cheque SET Status = 2, DateOfCollect = {SettlementDate} WHERE Id = {ChequeId}");
                    break;
                case StaleMutation.PaymentAmount:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Payment SET Amount = Amount + 1 WHERE Id = {PaymentId}");
                    break;
                case StaleMutation.ChequeAmount:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Cheque SET Amount = Amount + 1 WHERE Id = {ChequeId}");
                    break;
                case StaleMutation.Relationship:
                    var replacement = Cheque("EXEC-REPLACEMENT", Amount, ChequeStatus.SentToBank, AccountId);
                    Context.Cheques.Add(replacement);
                    await Context.SaveChangesAsync();
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Payment SET ChqeueId = {replacement.Id} WHERE Id = {PaymentId}");
                    break;
                case StaleMutation.SettlementJournal:
                    Context.ChequeSettlementJournals.Add(TestDataBuilder.Audit(new ChequeSettlementJournal
                    {
                        PaymentId = PaymentId,
                        ChequeId = ChequeId,
                        BankAccountId = AccountId,
                        Amount = Amount,
                        SettlementDate = SettlementDate,
                        SettlementType = ChequeSettlementType.Clearance
                    }));
                    await Context.SaveChangesAsync();
                    break;
                case StaleMutation.WorkflowGeneration:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Payment SET WorkflowGeneration = 2 WHERE Id = {PaymentId}");
                    break;
                case StaleMutation.AccountInactive:
                    await Context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE BankAccount SET IsDeleted = 1 WHERE Id = {AccountId}");
                    break;
            }
        }

        public Task ChangeVersionAsync(VersionMutation mutation, int caseId)
        {
            var version = Guid.NewGuid();
            return mutation switch
            {
                VersionMutation.Case => Context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE FinancialReconciliationCase SET Version = {version} WHERE Id = {caseId}"),
                VersionMutation.Payment => Context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Payment SET Version = {version} WHERE Id = {PaymentId}"),
                VersionMutation.Cheque => Context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Cheque SET Version = {version} WHERE Id = {ChequeId}"),
                VersionMutation.BankAccount => Context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE BankAccount SET Version = {version} WHERE Id = {AccountId}"),
                _ => throw new ArgumentOutOfRangeException(nameof(mutation))
            };
        }

        private async Task SeedAsync()
        {
            await TestDataBuilder.SeedAuditUserAsync(Context);
            Context.Users.AddRange(
                TestDataBuilder.User(Admin1, "execution-creator@example.test"),
                TestDataBuilder.User(Admin2, "execution-approver@example.test"),
                TestDataBuilder.User(Admin3, "execution-executor@example.test"));
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Execution Owner");
            var project = TestDataBuilder.Project("Execution Project");
            var tenant = TestDataBuilder.Tenant("execution");
            var deposit = TestDataBuilder.Deposit();
            Context.AddRange(owner, project, tenant, deposit);
            await Context.SaveChangesAsync();
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Execution Account",
                AccountValue = 5_000m,
            });
            Context.BankAccounts.Add(account);
            await Context.SaveChangesAsync();
            AccountId = account.Id;
            OriginalBalance = account.AccountValue;
            project.BankAccountsId = account.Id;
            var unit = TestDataBuilder.Unit(project.Id, "EXEC-1");
            Context.Units.Add(unit);
            await Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            Context.Contracts.Add(contract);
            await Context.SaveChangesAsync();

            var state = Kind switch
            {
                ExecutionKind.AlreadyPosted or ExecutionKind.NonExecutable => State.ClearPayment,
                ExecutionKind.Returned => State.BouncePayment,
                _ => State.PendingPayment
            };
            var chequeStatus = Kind == ExecutionKind.Placeholder
                ? ChequeStatus.Received
                : ChequeStatus.SentToBank;
            var cheque = Cheque($"EXEC-{Kind}", Amount, chequeStatus,
                Kind == ExecutionKind.Placeholder ? null : AccountId);
            var payment = TestDataBuilder.Audit(new PaymentEntity
            {
                ContractId = contract.Id,
                Amount = Amount,
                Date = new DateTime(2026, 6, 1),
                ObligationPeriodStart = new DateTime(2026, 6, 1),
                ObligationPeriodEnd = new DateTime(2026, 6, 30),
                Type = PaymentType.RentPayment,
                TypeOfPayment = TypeOfPayment.Cheque,
                State = state,
                WorkflowGeneration = null,
                Chqeue = cheque,
                Notes = string.Empty
            });
            Context.Payments.Add(payment);
            await Context.SaveChangesAsync();
            PaymentId = payment.Id;
            ChequeId = payment.ChqeueId!.Value;
            Context.ChangeTracker.Clear();
        }

        private FinancialReconciliationCaseService CaseService(string userId) => new(
            Context,
            Evaluator,
            new TestCurrentUser(userId),
            Storage,
            Microsoft.Extensions.Options.Options.Create(
                new FileStorageOptions { MaxFileSizeBytes = 1024 }));

        private Task<FinancialReconciliationCase> CurrentCaseAsync(int id) =>
            Context.FinancialReconciliationCases.AsNoTracking().SingleAsync(item => item.Id == id);

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }

    private static Cheque Cheque(
        string number,
        decimal amount,
        ChequeStatus status,
        int? accountId) => TestDataBuilder.Audit(new Cheque
    {
        ChequeNo = number,
        BankName = "Execution Bank",
        Amount = amount,
        ReceivedDate = new DateTime(2026, 2, 1),
        DateInsideAccount = status == ChequeStatus.SentToBank ? new DateTime(2026, 3, 1) : null,
        Status = status,
        BankAccountsId = accountId,
        CopyAtt = string.Empty,
        DateOfCollectAtt = string.Empty,
        BankStateAtt = string.Empty,
        ReturnReason = string.Empty
    });

    private static Microsoft.AspNetCore.Http.FormFile Pdf(string name)
    {
        var bytes = "%PDF-execution"u8.ToArray();
        return new Microsoft.AspNetCore.Http.FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", name)
        {
            Headers = new Microsoft.AspNetCore.Http.HeaderDictionary(),
            ContentType = "application/pdf"
        };
    }

    private sealed class TestCurrentUser(string id) : ICurrentUser
    {
        public string UserId => id;
        public string UserName => id;
        public bool IsAuthenticated => true;
        public bool IsInRole(string role) => role == ApplicationRoles.Admin;
    }
}
