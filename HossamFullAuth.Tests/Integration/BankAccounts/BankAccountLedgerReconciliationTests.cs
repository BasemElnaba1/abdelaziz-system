using System.Net;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Options;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FinancialReconciliation;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Tests.Integration.BankAccountModule;

public sealed class BankAccountLedgerReconciliationTests
{
    // ------------------------------------------------------------------
    // Reconciliation posting (Step 35)
    // ------------------------------------------------------------------

    [Fact]
    public async Task PostingExecution_CreatesOneLedgerTransactionMatchingExecutionAndJournal()
    {
        await using var scenario = await ReconciliationScenario.CreateAsync(ReconciliationKind.PostNow);
        var approved = await scenario.ApproveAsync();
        var preview = await scenario.Executor.GetPreviewAsync(approved.Id, "Executor");
        Assert.NotNull(preview);
        Assert.True(preview!.CanExecute, preview.BlockReason);
        var balanceBefore = await scenario.BalanceAsync();

        var result = await scenario.Executor.ExecuteAsync(Confirmed(preview));
        Assert.True(result.Succeeded, result.Error);
        scenario.Context.ChangeTracker.Clear();

        var execution = await scenario.Context.FinancialReconciliationExecutions.AsNoTracking()
            .SingleAsync();
        var journal = await scenario.Context.ChequeSettlementJournals.AsNoTracking()
            .SingleAsync();
        var transaction = Assert.Single(await scenario.TransactionsAsync(
            BankAccountTransactionType.ReconciliationChequePosting));
        Assert.Equal(BankAccountTransactionDirection.Credit, transaction.Direction);
        Assert.Equal(execution.Id, transaction.FinancialReconciliationExecutionId);
        Assert.Equal(journal.Id, transaction.ChequeSettlementJournalId);
        Assert.Equal(execution.PaymentId, transaction.PaymentId);
        Assert.Equal(execution.ChequeId, transaction.ChequeId);
        Assert.Equal(execution.BankAccountId, transaction.BankAccountId);
        Assert.Equal(execution.Amount, transaction.Amount);
        Assert.Equal(execution.BankBalanceBefore, transaction.BalanceBefore);
        Assert.Equal(execution.BankBalanceAfter, transaction.BalanceAfter);
        Assert.Equal(execution.ConfirmedSettlementDate, transaction.TransactionDate);
        Assert.Equal(balanceBefore, transaction.BalanceBefore);
        Assert.Equal(balanceBefore + ReconciliationScenario.Amount, transaction.BalanceAfter);

        var duplicate = await scenario.Executor.ExecuteAsync(Confirmed(preview));
        Assert.Equal(FinancialReconciliationExecutionOperationStatus.AlreadyExecuted, duplicate.Status);
        scenario.Context.ChangeTracker.Clear();
        Assert.Single(await scenario.TransactionsAsync(
            BankAccountTransactionType.ReconciliationChequePosting));
        Assert.Equal(balanceBefore + ReconciliationScenario.Amount, await scenario.BalanceAsync());

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Context)
            .EvaluateAsync(scenario.AccountId);
        Assert.True(integrity!.IsHealthy);
        var reconciliationIntegrity = await scenario.IntegrityEvaluator().EvaluateAsync(execution.Id);
        Assert.Equal(FinancialReconciliationIntegrityStatus.Healthy, reconciliationIntegrity!.Status);
    }

    [Fact]
    public async Task HistoricalAlreadyPostedExecution_CreatesNoLedgerTransaction()
    {
        await using var scenario = await ReconciliationScenario.CreateAsync(ReconciliationKind.AlreadyPosted);
        var approved = await scenario.ApproveAsync();
        var preview = await scenario.Executor.GetPreviewAsync(approved.Id, "Executor");
        var balanceBefore = await scenario.BalanceAsync();

        var result = await scenario.Executor.ExecuteAsync(Confirmed(preview!));

        Assert.True(result.Succeeded, result.Error);
        scenario.Context.ChangeTracker.Clear();
        Assert.Empty(await scenario.Context.BankAccountTransactions.AsNoTracking()
            .Where(item => item.FinancialReconciliationExecutionId != null)
            .ToListAsync());
        Assert.Empty(await scenario.Context.ChequeSettlementJournals.ToListAsync());
        Assert.Equal(balanceBefore, await scenario.BalanceAsync());
        var integrity = await new BankAccountLedgerIntegrityService(scenario.Context)
            .EvaluateAsync(scenario.AccountId);
        Assert.True(integrity!.IsHealthy);
    }

    [Fact]
    public async Task ReturnedExecution_CreatesNoLedgerTransaction()
    {
        await using var scenario = await ReconciliationScenario.CreateAsync(ReconciliationKind.Returned);
        var approved = await scenario.ApproveAsync();
        var preview = await scenario.Executor.GetPreviewAsync(approved.Id, "Executor");
        var balanceBefore = await scenario.BalanceAsync();

        var result = await scenario.Executor.ExecuteAsync(Confirmed(preview!));

        Assert.True(result.Succeeded, result.Error);
        scenario.Context.ChangeTracker.Clear();
        Assert.Empty(await scenario.Context.BankAccountTransactions.AsNoTracking()
            .Where(item => item.FinancialReconciliationExecutionId != null)
            .ToListAsync());
        Assert.Equal(balanceBefore, await scenario.BalanceAsync());
    }

    [Fact]
    public async Task PlaceholderRemovalExecution_CreatesNoLedgerTransaction()
    {
        await using var scenario = await ReconciliationScenario.CreateAsync(ReconciliationKind.Placeholder);
        var approved = await scenario.ApproveAsync();
        var preview = await scenario.Executor.GetPreviewAsync(approved.Id, "Executor");
        var balanceBefore = await scenario.BalanceAsync();

        var result = await scenario.Executor.ExecuteAsync(Confirmed(preview!));

        Assert.True(result.Succeeded, result.Error);
        scenario.Context.ChangeTracker.Clear();
        Assert.Empty(await scenario.Context.BankAccountTransactions.AsNoTracking()
            .Where(item => item.FinancialReconciliationExecutionId != null)
            .ToListAsync());
        Assert.Equal(balanceBefore, await scenario.BalanceAsync());
    }

    [Fact]
    public async Task MissingLedgerEvidence_ReconciliationIntegrityIsCriticalConflict()
    {
        await using var scenario = await ReconciliationScenario.CreateAsync(ReconciliationKind.PostNow);
        var approved = await scenario.ApproveAsync();
        var preview = await scenario.Executor.GetPreviewAsync(approved.Id, "Executor");
        var result = await scenario.Executor.ExecuteAsync(Confirmed(preview!));
        Assert.True(result.Succeeded, result.Error);
        var executionId = result.ExecutionId!.Value;

        await scenario.Context.Database.ExecuteSqlRawAsync(
            "DELETE FROM BankAccountTransaction WHERE FinancialReconciliationExecutionId = {0}",
            executionId);
        scenario.Context.ChangeTracker.Clear();

        var integrity = await scenario.IntegrityEvaluator().EvaluateAsync(executionId);
        Assert.Equal(FinancialReconciliationIntegrityStatus.CriticalConflict, integrity!.Status);
        Assert.Contains(integrity.Issues,
            issue => issue.ReasonCode == FinancialReconciliationIntegrityReasonCode.BankAccountLedgerMissing);
    }

    [Fact]
    public async Task MismatchedLedgerEvidence_ReconciliationIntegrityIsCriticalConflict()
    {
        await using var scenario = await ReconciliationScenario.CreateAsync(ReconciliationKind.PostNow);
        var approved = await scenario.ApproveAsync();
        var preview = await scenario.Executor.GetPreviewAsync(approved.Id, "Executor");
        var result = await scenario.Executor.ExecuteAsync(Confirmed(preview!));
        Assert.True(result.Succeeded, result.Error);
        var executionId = result.ExecutionId!.Value;

        // Shift the ledger row's before/after balances: per-row arithmetic stays
        // valid, but the evidence no longer agrees with the recorded execution.
        await scenario.Context.Database.ExecuteSqlRawAsync(
            """
            UPDATE BankAccountTransaction
            SET BalanceBefore = BalanceBefore + 1, BalanceAfter = BalanceAfter + 1
            WHERE FinancialReconciliationExecutionId = {0}
            """,
            executionId);
        scenario.Context.ChangeTracker.Clear();

        var integrity = await scenario.IntegrityEvaluator().EvaluateAsync(executionId);
        Assert.Equal(FinancialReconciliationIntegrityStatus.CriticalConflict, integrity!.Status);
        Assert.Contains(integrity.Issues,
            issue => issue.ReasonCode == FinancialReconciliationIntegrityReasonCode.BankAccountLedgerMismatch);
    }

    // ------------------------------------------------------------------
    // Concurrent posting (Step 39)
    // ------------------------------------------------------------------

    [Fact]
    public async Task ConcurrentCashPostings_NeverCorruptBalanceOrLedgerChain()
    {
        await using var scenario = await ConcurrentPaymentScenario.CreateAsync(paymentCount: 2);
        var databasePath = Path.Combine(
            Path.GetTempPath(), $"ledger-concurrency-{Guid.NewGuid():N}.db");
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

            async Task<(bool Succeeded, Exception? Error)> RecordAsync(int paymentId)
            {
                try
                {
                    await using var context = new AppDbContext(options, new FixedCurrentUser());
                    var payment = await context.Payments.AsNoTracking()
                        .SingleAsync(item => item.Id == paymentId);
                    var service = new PaymentRecordingService(
                        new Repositories.UnitOfWork(context),
                        new FakeFileStorageService(),
                        new FixedCurrentUser(),
                        Microsoft.Extensions.Logging.Abstractions.NullLogger<PaymentRecordingService>.Instance);
                    var result = service.Record(new ViewModels.Payment.ViewPaymentViewModel
                    {
                        Id = paymentId,
                        Version = payment.Version,
                        Amount = ConcurrentPaymentScenario.Amount,
                        TypeOfPayment = TypeOfPayment.Cash,
                        Notes = "concurrent",
                        Cash = new ViewModels.Cash.ViewCashViewModel
                        {
                            Amount = ConcurrentPaymentScenario.Amount,
                            ReceivedDate = ConcurrentPaymentScenario.ReceivedDate,
                            DateInsideAccount = ConcurrentPaymentScenario.ReceivedDate
                        }
                    });
                    return (result.Succeeded, null);
                }
                catch (Exception exception)
                {
                    return (false, exception);
                }
            }

            var outcomes = await Task.WhenAll(
                RecordAsync(scenario.FirstPaymentId),
                RecordAsync(scenario.SecondPaymentId));

            // Every outcome is a clean result or a clean concurrency/persistence failure;
            // a failure must never be an unexpected corruption signal.
            foreach (var (_, error) in outcomes)
            {
                Assert.True(error == null
                            || error is DbUpdateConcurrencyException
                            || error is DbUpdateException
                            || error is SqliteException,
                    $"Unexpected posting failure: {error}");
            }

            await using var verification = new AppDbContext(options, new FixedCurrentUser());
            var succeeded = await verification.Payments.AsNoTracking()
                .Where(item => item.Id == scenario.FirstPaymentId || item.Id == scenario.SecondPaymentId)
                .Where(item => item.State == State.ClearPayment)
                .CountAsync();
            var expectedCredits = outcomes.Count(outcome => outcome.Succeeded);
            Assert.Equal(expectedCredits, succeeded);

            var cashRows = await verification.Cash.AsNoTracking().CountAsync();
            Assert.Equal(succeeded, cashRows);
            var ledgerCredits = await verification.BankAccountTransactions.AsNoTracking()
                .Where(item => item.BankAccountId == scenario.AccountId
                               && item.TransactionType == BankAccountTransactionType.CashPaymentReceipt)
                .CountAsync();
            Assert.Equal(succeeded, ledgerCredits);

            var account = await verification.BankAccounts.AsNoTracking()
                .SingleAsync(item => item.Id == scenario.AccountId);
            Assert.Equal(ConcurrentPaymentScenario.InitialBalance
                         + succeeded * ConcurrentPaymentScenario.Amount,
                account.AccountValue);

            // The persisted chain must be exact: baseline + opening + each credit.
            var baseline = await verification.BankAccountLedgerBaselines.AsNoTracking()
                .SingleAsync(item => item.BankAccountId == scenario.AccountId);
            var transactions = await verification.BankAccountTransactions.AsNoTracking()
                .Where(item => item.BankAccountId == scenario.AccountId)
                .OrderBy(item => item.Id)
                .ToListAsync();
            var reconstructed = baseline.OpeningBalance;
            foreach (var transaction in transactions)
            {
                Assert.Equal(reconstructed, transaction.BalanceBefore);
                reconstructed += transaction.Direction == BankAccountTransactionDirection.Credit
                    ? transaction.Amount
                    : -transaction.Amount;
                Assert.Equal(reconstructed, transaction.BalanceAfter);
            }
            Assert.Equal(account.AccountValue, reconstructed);
            var befores = transactions.Select(item => item.BalanceBefore).ToList();
            Assert.Equal(befores.Count, befores.Distinct().Count());

            var integrity = await new BankAccountLedgerIntegrityService(verification)
                .EvaluateAsync(scenario.AccountId);
            Assert.True(integrity!.IsHealthy);
        }
        finally
        {
            if (File.Exists(databasePath)) File.Delete(databasePath);
        }
    }

    // ------------------------------------------------------------------
    // Admin ledger UI (Steps 26-27, 38)
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(null, null, HttpStatusCode.Unauthorized)]
    [InlineData(ApplicationRoles.Owner, TestDataBuilder.AuditUserId, HttpStatusCode.Forbidden)]
    [InlineData(ApplicationRoles.Employee, TestDataBuilder.AuditUserId, HttpStatusCode.Forbidden)]
    [InlineData(ApplicationRoles.Admin, TestDataBuilder.AuditUserId, HttpStatusCode.OK)]
    public async Task LedgerPages_AreAdminOnly(
        string? role,
        string? userId,
        HttpStatusCode expected)
    {
        using var factory = new CustomWebApplicationFactory();
        var accountId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Ledger Page Owner");
            context.Owners.Add(owner);
            await context.SaveChangesAsync();
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Ledger Page Account",
                AccountValue = 2_000m,
            });
            context.BankAccounts.Add(account);
            await context.SaveChangesAsync();
            accountId = account.Id;
        });
        using var client = userId is null
            ? factory.CreateUnauthenticatedClient()
            : factory.CreateAuthenticatedClient(userId, role!);

        var transactions = await client.GetAsync($"/BankAccount/Transactions/{accountId}");
        var overview = await client.GetAsync("/BankAccount/LedgerIntegrity");

        Assert.Equal(expected, transactions.StatusCode);
        Assert.Equal(expected, overview.StatusCode);
    }

    [Fact]
    public async Task LedgerPages_RenderReadOnlyEvidenceWithoutMutationControls()
    {
        using var factory = new CustomWebApplicationFactory();
        var accountId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Ledger Render Owner");
            context.Owners.Add(owner);
            await context.SaveChangesAsync();
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Ledger Render Account",
                AccountValue = 3_000m,
            });
            context.BankAccounts.Add(account);
            await context.SaveChangesAsync();
            accountId = account.Id;
        });
        using var client = factory.CreateAuthenticatedClient(
            TestDataBuilder.AuditUserId, ApplicationRoles.Admin);

        var transactionsResponse = await client.GetAsync($"/BankAccount/Transactions/{accountId}");
        var transactionsHtml = await transactionsResponse.Content.ReadAsStringAsync();
        Assert.True(transactionsResponse.IsSuccessStatusCode,
            $"Transactions page failed: {transactionsResponse.StatusCode}\n{transactionsHtml[..Math.Min(2_000, transactionsHtml.Length)]}");
        Assert.Contains("OpeningBalance", transactionsHtml);
        Assert.Contains("3,000.00", transactionsHtml);
        Assert.Contains("Healthy", transactionsHtml);
        Assert.DoesNotContain("Delete Transaction", transactionsHtml);
        Assert.DoesNotContain("Edit Transaction", transactionsHtml);

        var overviewResponse = await client.GetAsync("/BankAccount/LedgerIntegrity");
        var overviewHtml = await overviewResponse.Content.ReadAsStringAsync();
        Assert.True(overviewResponse.IsSuccessStatusCode,
            $"LedgerIntegrity page failed: {overviewResponse.StatusCode}\n{overviewHtml[..Math.Min(2_000, overviewHtml.Length)]}");
        Assert.Contains("Ledger Render Account", overviewHtml);
        Assert.Contains("Healthy", overviewHtml);

        var detailsHtml = await client.GetStringAsync($"/BankAccount/Get/{accountId}");
        Assert.Contains("Ledger Status", detailsHtml);
        Assert.Contains("View Transactions", detailsHtml);
    }

    private static FinancialReconciliationExecutionForm Confirmed(
        FinancialReconciliationExecutionPreviewViewModel preview)
    {
        preview.Form.ConfirmExecution = true;
        return preview.Form;
    }

    private enum ReconciliationKind { AlreadyPosted, PostNow, Returned, Placeholder }

    private sealed class TestAdminUser(string id) : ICurrentUser
    {
        public string UserId => id;
        public string UserName => id;
        public bool IsAuthenticated => true;
        public bool IsInRole(string role) => role == ApplicationRoles.Admin;
    }

    private sealed class ReconciliationScenario : IAsyncDisposable
    {
        public const decimal Amount = 1_000m;
        private const decimal OriginalBalance = 5_000m;
        private static readonly DateTime SettlementDate = new(2026, 3, 5);
        private static readonly DateTime ReturnDate = new(2026, 3, 6);
        private const string ReturnReason = "Returned by the issuing bank after review.";
        private const string Admin1 = "ledger-admin-creator";
        private const string Admin2 = "ledger-admin-approver";
        private const string Admin3 = "ledger-admin-executor";

        private ReconciliationScenario(SqliteTestDatabase database, ReconciliationKind kind)
        {
            Database = database;
            Kind = kind;
            Evaluator = new PaymentFinancialCollectionEvaluator(database.Context);
            Executor = new FinancialReconciliationExecutionService(
                database.Context, Evaluator, new TestAdminUser(Admin3));
        }

        public SqliteTestDatabase Database { get; }
        private ReconciliationKind Kind { get; }
        public AppDbContext Context => Database.Context;
        public PaymentFinancialCollectionEvaluator Evaluator { get; }
        public FinancialReconciliationExecutionService Executor { get; }
        public int AccountId { get; private set; }
        public int PaymentId { get; private set; }
        public int ChequeId { get; private set; }

        public static async Task<ReconciliationScenario> CreateAsync(ReconciliationKind kind)
        {
            var scenario = new ReconciliationScenario(await SqliteTestDatabase.CreateAsync(), kind);
            await scenario.SeedAsync();
            return scenario;
        }

        private async Task SeedAsync()
        {
            await TestDataBuilder.SeedAuditUserAsync(Context);
            Context.Users.AddRange(
                TestDataBuilder.User(Admin1, "ledger-creator@example.test"),
                TestDataBuilder.User(Admin2, "ledger-approver@example.test"),
                TestDataBuilder.User(Admin3, "ledger-executor@example.test"));
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Ledger Reconciliation Owner");
            var project = TestDataBuilder.Project("Ledger Reconciliation Project");
            var tenant = TestDataBuilder.Tenant("ledger-recon");
            var deposit = TestDataBuilder.Deposit();
            Context.AddRange(owner, project, tenant, deposit);
            await Context.SaveChangesAsync();
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Ledger Reconciliation Account",
                AccountValue = OriginalBalance,
            });
            Context.BankAccounts.Add(account);
            await Context.SaveChangesAsync();
            AccountId = account.Id;
            project.BankAccountsId = account.Id;
            var unit = TestDataBuilder.Unit(project.Id, "LREC-1");
            Context.Units.Add(unit);
            await Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            Context.Contracts.Add(contract);
            await Context.SaveChangesAsync();

            var state = Kind switch
            {
                ReconciliationKind.AlreadyPosted => State.ClearPayment,
                ReconciliationKind.Returned => State.BouncePayment,
                _ => State.PendingPayment
            };
            var chequeStatus = Kind == ReconciliationKind.Placeholder
                ? ChequeStatus.Received
                : ChequeStatus.SentToBank;
            var cheque = TestDataBuilder.Audit(new Cheque
            {
                ChequeNo = $"LREC-{Kind}",
                BankName = "Ledger Reconciliation Bank",
                Amount = Amount,
                ReceivedDate = new DateTime(2026, 2, 1),
                DateInsideAccount = chequeStatus == ChequeStatus.SentToBank
                    ? new DateTime(2026, 3, 1)
                    : null,
                Status = chequeStatus,
                BankAccountsId = Kind == ReconciliationKind.Placeholder ? null : AccountId,
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                BankStateAtt = string.Empty,
                ReturnReason = string.Empty
            });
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

        public async Task<FinancialReconciliationCase> ApproveAsync()
        {
            var creator = CaseService(Admin1);
            var reviewer = CaseService(Admin2);
            var created = await creator.CreateAsync(PaymentId);
            Assert.True(created.Succeeded, created.Error);
            var item = await CaseAsync(created.CaseId!.Value);
            var decision = Kind switch
            {
                ReconciliationKind.AlreadyPosted => FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted,
                ReconciliationKind.PostNow => FinancialReconciliationDecision.ConfirmClearanceRequiresPosting,
                ReconciliationKind.Returned => FinancialReconciliationDecision.ConfirmChequeReturned,
                _ => FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists
            };
            var posting = Kind switch
            {
                ReconciliationKind.AlreadyPosted => FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted,
                ReconciliationKind.PostNow => FinancialReconciliationPostingKnowledge.ConfirmedNotPosted,
                _ => FinancialReconciliationPostingKnowledge.NotApplicable
            };
            var updated = await creator.UpdateDecisionAsync(new FinancialReconciliationDecisionForm
            {
                CaseId = item.Id,
                Version = item.Version,
                IssueType = item.IssueType,
                ProposedDecision = decision,
                PostingKnowledge = posting,
                ProposedBankAccountId = Kind is ReconciliationKind.AlreadyPosted or ReconciliationKind.PostNow
                    ? AccountId
                    : null,
                ProposedSettlementDate = Kind is ReconciliationKind.AlreadyPosted or ReconciliationKind.PostNow
                    ? SettlementDate
                    : null,
                ProposedReturnDate = Kind == ReconciliationKind.Returned ? ReturnDate : null,
                ProposedReturnReason = Kind == ReconciliationKind.Returned ? ReturnReason : string.Empty,
                Notes = "The approved evidence and historical records support this typed reconciliation decision."
            });
            Assert.True(updated.Succeeded, updated.Error);
            item = await CaseAsync(item.Id);
            var evidenceType = Kind == ReconciliationKind.Returned
                ? FinancialReconciliationEvidenceType.ReturnDocument
                : Kind == ReconciliationKind.Placeholder
                    ? FinancialReconciliationEvidenceType.AccountantConfirmation
                    : FinancialReconciliationEvidenceType.BankStatement;
            var evidence = await creator.AddEvidenceAsync(new FinancialReconciliationEvidenceUploadForm
            {
                CaseId = item.Id,
                Version = item.Version,
                EvidenceType = evidenceType,
                File = Pdf($"ledger-{Kind}.pdf"),
                Notes = "Approved supporting evidence."
            });
            Assert.True(evidence.Succeeded, evidence.Error);
            item = await CaseAsync(item.Id);
            var submitted = await creator.SubmitAsync(new FinancialReconciliationTransitionForm
                { CaseId = item.Id, Version = item.Version });
            Assert.True(submitted.Succeeded, submitted.Error);
            item = await CaseAsync(item.Id);
            var approved = await reviewer.ApproveAsync(new FinancialReconciliationTransitionForm
                { CaseId = item.Id, Version = item.Version });
            Assert.True(approved.Succeeded, approved.Error);
            return await CaseAsync(item.Id);
        }

        private FinancialReconciliationCaseService CaseService(string userId) => new(
            Context,
            Evaluator,
            new TestAdminUser(userId),
            new FakeFileStorageService(),
            Microsoft.Extensions.Options.Options.Create(new FileStorageOptions { MaxFileSizeBytes = 1024 }));

        public FinancialReconciliationIntegrityEvaluator IntegrityEvaluator() =>
            new(Context, Evaluator);

        public Task<decimal> BalanceAsync() => Context.BankAccounts.AsNoTracking()
            .Where(item => item.Id == AccountId)
            .Select(item => item.AccountValue)
            .SingleAsync();

        public async Task<List<BankAccountTransaction>> TransactionsAsync(
            BankAccountTransactionType type) =>
            await Context.BankAccountTransactions.AsNoTracking()
                .Where(item => item.BankAccountId == AccountId && item.TransactionType == type)
                .ToListAsync();

        private Task<FinancialReconciliationCase> CaseAsync(int id) =>
            Context.FinancialReconciliationCases.AsNoTracking().SingleAsync(item => item.Id == id);

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }

    private sealed class ConcurrentPaymentScenario : IAsyncDisposable
    {
        public const decimal InitialBalance = 5_000m;
        public const decimal Amount = 1_000m;
        public static readonly DateTime ReceivedDate = new(2026, 2, 10);

        private ConcurrentPaymentScenario(SqliteTestDatabase database)
        {
            Database = database;
        }

        public SqliteTestDatabase Database { get; }
        public int AccountId { get; private set; }
        public int FirstPaymentId { get; private set; }
        public int SecondPaymentId { get; private set; }

        public static async Task<ConcurrentPaymentScenario> CreateAsync(int paymentCount)
        {
            var database = await SqliteTestDatabase.CreateAsync();
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Concurrent Owner");
            database.Context.Owners.Add(owner);
            await database.Context.SaveChangesAsync();
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Concurrent Account",
                AccountValue = InitialBalance,
            });
            database.Context.BankAccounts.Add(account);
            await database.Context.SaveChangesAsync();
            var project = TestDataBuilder.Project("Concurrent Project");
            project.OwnerId = owner.Id;
            project.BankAccountsId = account.Id;
            var tenant = TestDataBuilder.Tenant("concurrent");
            var deposit = TestDataBuilder.Deposit();
            database.Context.AddRange(project, tenant, deposit);
            await database.Context.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id, "CON-1", UnitState.Occupied);
            database.Context.Units.Add(unit);
            await database.Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            database.Context.Contracts.Add(contract);
            await database.Context.SaveChangesAsync();

            var paymentIds = new List<int>();
            for (var index = 0; index < paymentCount; index++)
            {
                var payment = TestDataBuilder.Payment(
                    contract.Id, Amount, new DateTime(2026, 2, 1).AddMonths(index), State.PendingPayment);
                payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
                payment.TypeOfPayment = TypeOfPayment.Cash;
                payment.Cash = null!;
                payment.CashId = null;
                database.Context.Payments.Add(payment);
                await database.Context.SaveChangesAsync();
                paymentIds.Add(payment.Id);
            }
            database.Context.ChangeTracker.Clear();
            return new ConcurrentPaymentScenario(database)
            {
                AccountId = account.Id,
                FirstPaymentId = paymentIds[0],
                SecondPaymentId = paymentIds[1]
            };
        }

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }

    private static Microsoft.AspNetCore.Http.FormFile Pdf(string name)
    {
        var bytes = "%PDF-ledger"u8.ToArray();
        return new Microsoft.AspNetCore.Http.FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", name)
        {
            Headers = new Microsoft.AspNetCore.Http.HeaderDictionary(),
            ContentType = "application/pdf"
        };
    }
}
