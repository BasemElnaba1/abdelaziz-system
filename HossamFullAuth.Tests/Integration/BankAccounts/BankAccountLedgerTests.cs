using System.Net;
using System.Reflection;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Cheques;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.Salary;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.Cash;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Transfer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Tests.Integration.BankAccountModule;

public sealed class BankAccountLedgerTests
{
    // ------------------------------------------------------------------
    // Baseline and new-account opening evidence (Steps 31-32)
    // ------------------------------------------------------------------

    [Fact]
    public async Task NewAccount_WithOpeningBalance_CreatesBaselineAndOpeningEvidence()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var ownerId = await SeedOwnerAsync(database);
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Ledger Opening Account",
            AccountValue = 2_500m,
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();

        var baseline = await database.Context.BankAccountLedgerBaselines.AsNoTracking()
            .SingleAsync(item => item.BankAccountId == account.Id);
        Assert.Equal(0m, baseline.OpeningBalance);
        var opening = await database.Context.BankAccountTransactions.AsNoTracking()
            .SingleAsync(item => item.BankAccountId == account.Id);
        Assert.Equal(BankAccountTransactionType.OpeningBalance, opening.TransactionType);
        Assert.Equal(BankAccountTransactionDirection.Credit, opening.Direction);
        Assert.Equal(2_500m, opening.Amount);
        Assert.Equal(0m, opening.BalanceBefore);
        Assert.Equal(2_500m, opening.BalanceAfter);
        Assert.Null(opening.PaymentId);
        Assert.Null(opening.CashId);
        Assert.Null(opening.TransferId);
        Assert.Null(opening.ChequeId);
        Assert.Null(opening.ChequeSettlementJournalId);
        Assert.Null(opening.FinancialReconciliationExecutionId);
        Assert.Null(opening.ExpenseId);
        Assert.Null(opening.SalaryId);
        Assert.Null(opening.InstallmentId);

        var integrity = await new BankAccountLedgerIntegrityService(database.Context)
            .EvaluateAsync(account.Id);
        Assert.NotNull(integrity);
        Assert.True(integrity!.IsHealthy);
        Assert.Equal(2_500m, integrity.ReconstructedBalance);
    }

    [Fact]
    public async Task NewAccount_ZeroBalance_CreatesBaselineWithoutTransaction()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var ownerId = await SeedOwnerAsync(database);
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Zero Balance Account",
            AccountValue = 0m,
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();

        Assert.Single(await database.Context.BankAccountLedgerBaselines.AsNoTracking()
            .Where(item => item.BankAccountId == account.Id).ToListAsync());
        Assert.Empty(await database.Context.BankAccountTransactions.AsNoTracking()
            .Where(item => item.BankAccountId == account.Id).ToListAsync());
        var integrity = await new BankAccountLedgerIntegrityService(database.Context)
            .EvaluateAsync(account.Id);
        Assert.True(integrity!.IsHealthy);
    }

    [Fact]
    public async Task ServiceCreate_WithOpeningBalance_CreatesDurableEvidence()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var ownerId = await SeedOwnerAsync(database);
        var service = CreateAccountService(database);

        var created = service.Create(new CreateBankAccountViewModel
        {
            AccountName = "Service Opening Account",
            AccountValue = 1_750m
        });

        Assert.True(created);
        database.Context.ChangeTracker.Clear();
        var account = await database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(item => item.AccountName == "Service Opening Account");
        var baseline = await database.Context.BankAccountLedgerBaselines.AsNoTracking()
            .SingleAsync(item => item.BankAccountId == account.Id);
        Assert.Equal(0m, baseline.OpeningBalance);
        var opening = await database.Context.BankAccountTransactions.AsNoTracking()
            .SingleAsync(item => item.BankAccountId == account.Id);
        Assert.Equal(BankAccountTransactionType.OpeningBalance, opening.TransactionType);
        Assert.Equal(1_750m, opening.BalanceAfter);
    }

    [Fact]
    public async Task ServiceCreate_WhenPersistenceFails_RollsBackAccountBaselineAndLedger()
    {
        var failure = new FailingSaveChangesInterceptor();
        await using var database = await SqliteTestDatabase.CreateAsync([failure]);
        var ownerId = await SeedOwnerAsync(database);
        failure.FailOnNextSave();

        var created = CreateAccountService(database).Create(new CreateBankAccountViewModel
        {
            AccountName = "Rolled Back Account",
            AccountValue = 500m
        });

        Assert.False(created);
        database.Context.ChangeTracker.Clear();
        Assert.Empty(await database.Context.BankAccounts.AsNoTracking()
            .Where(item => item.AccountName == "Rolled Back Account").ToListAsync());
        Assert.Empty(await database.Context.BankAccountLedgerBaselines.AsNoTracking().ToListAsync());
        Assert.Empty(await database.Context.BankAccountTransactions.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task EditAccount_DirectBalanceChangeWithoutLedgerEvidence_IsRejected()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var ownerId = await SeedOwnerAsync(database);
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Guarded Account",
            AccountValue = 1_000m,
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();

        var tracked = await database.Context.BankAccounts.SingleAsync(item => item.Id == account.Id);
        tracked.AccountValue += 5m;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            database.Context.SaveChangesAsync());
        database.Context.ChangeTracker.Clear();

        Assert.Equal(1_000m, (await database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(item => item.Id == account.Id)).AccountValue);
    }

    [Fact]
    public async Task DuplicateBaseline_IsPreventedByUniqueIndex()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var ownerId = await SeedOwnerAsync(database);
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Baseline Guard Account",
            AccountValue = 100m,
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<SqliteException>(() =>
            database.Context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO BankAccountLedgerBaseline
                    (BankAccountId, OpeningBalance, ActivatedDate, CreateDate, IsDeleted, CreatedByUser, UpdatedByUser)
                VALUES ({0}, 0, '2026-08-23 00:00:00', '2026-08-23 00:00:00', 0, {1}, {1});
                """,
                account.Id, TestDataBuilder.AuditUserId));
    }

    [Fact]
    public async Task DuplicateOpeningTransaction_IsPreventedByUniqueIndex()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var ownerId = await SeedOwnerAsync(database);
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Opening Guard Account",
            AccountValue = 100m,
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<SqliteException>(() =>
            database.Context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO BankAccountTransaction
                    (BankAccountId, TransactionType, Direction, Amount, BalanceBefore, BalanceAfter,
                     TransactionDate, Description, CreateDate, IsDeleted, CreatedByUser, UpdatedByUser)
                VALUES ({0}, 1, 1, 10, 100, 110,
                        '2026-08-23 00:00:00', 'duplicate opening', '2026-08-23 00:00:00', 0, {1}, {1});
                """,
                account.Id, TestDataBuilder.AuditUserId));
    }

    [Fact]
    public async Task AdoptionBaselineShape_ExistingAccount_ReconstructsAndIsHealthy()
    {
        // Mirrors the migration cutover shape: an account that existed before the
        // ledger receives one adoption baseline equal to its balance and no
        // fabricated transactions.
        await using var database = await SqliteTestDatabase.CreateAsync();
        var ownerId = await SeedOwnerAsync(database);
        await database.Context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO BankAccount (AccountName, AccountValue, CreateDate, IsDeleted, CreatedByUser, UpdatedByUser, Version)
            VALUES ('Adopted Account', 4321.50, '2026-01-01 00:00:00', 0, {0}, {0}, {1});
            """,
            TestDataBuilder.AuditUserId, Guid.NewGuid().ToString().ToUpperInvariant());
        var accountId = await database.Context.BankAccounts.AsNoTracking()
            .Where(item => item.AccountName == "Adopted Account")
            .Select(item => item.Id)
            .SingleAsync();
        await database.Context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO BankAccountLedgerBaseline
                (BankAccountId, OpeningBalance, ActivatedDate, CreateDate, IsDeleted, CreatedByUser, UpdatedByUser)
            VALUES ({0}, 4321.50, '2026-08-23 13:01:26', '2026-08-23 13:01:26', 0, {1}, {1});
            """,
            accountId, TestDataBuilder.AuditUserId);
        database.Context.ChangeTracker.Clear();

        var integrity = await new BankAccountLedgerIntegrityService(database.Context)
            .EvaluateAsync(accountId);

        Assert.NotNull(integrity);
        Assert.True(integrity!.IsHealthy);
        Assert.Equal(4_321.50m, integrity.ReconstructedBalance);
        Assert.Equal(1, integrity.BaselineCount);
        Assert.Equal(0, integrity.TransactionCount);
        Assert.Equal(4_321.50m, (await database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(item => item.Id == accountId)).AccountValue);
    }

    // ------------------------------------------------------------------
    // Cash / Transfer posting (Step 33)
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task Recording_CreatesExactlyOneLedgerTransactionWithCorrectEvidence(TypeOfPayment method)
    {
        await using var scenario = await LedgerPaymentScenario.CreateAsync(method);
        var balanceBefore = await scenario.AccountValueAsync();

        var result = scenario.CreateRecordingService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var expectedType = method == TypeOfPayment.Cash
            ? BankAccountTransactionType.CashPaymentReceipt
            : BankAccountTransactionType.TransferPaymentReceipt;
        var transaction = Assert.Single(await scenario.TransactionsAsync(expectedType));
        Assert.Equal(BankAccountTransactionDirection.Credit, transaction.Direction);
        Assert.Equal(LedgerPaymentScenario.Amount, transaction.Amount);
        Assert.Equal(balanceBefore, transaction.BalanceBefore);
        Assert.Equal(balanceBefore + LedgerPaymentScenario.Amount, transaction.BalanceAfter);
        Assert.Equal(scenario.AccountId, transaction.BankAccountId);
        Assert.Equal(scenario.PaymentId, transaction.PaymentId);
        var payment = await scenario.PaymentAsync();
        if (method == TypeOfPayment.Cash)
        {
            Assert.Equal(payment.CashId, transaction.CashId);
            Assert.Null(transaction.TransferId);
            Assert.Equal(LedgerPaymentScenario.ReceivedDate, transaction.TransactionDate);
        }
        else
        {
            Assert.Equal(payment.TransferId, transaction.TransferId);
            Assert.Null(transaction.CashId);
            Assert.Equal(LedgerPaymentScenario.ReceivedDate, transaction.TransactionDate);
        }
        Assert.Null(transaction.ChequeId);
        Assert.Null(transaction.ChequeSettlementJournalId);
        Assert.Equal(balanceBefore + LedgerPaymentScenario.Amount, await scenario.AccountValueAsync());

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context)
            .EvaluateAsync(scenario.AccountId);
        Assert.True(integrity!.IsHealthy);
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task DuplicateRecording_CreatesNoSecondLedgerTransaction(TypeOfPayment method)
    {
        await using var scenario = await LedgerPaymentScenario.CreateAsync(method);
        Assert.True(scenario.CreateRecordingService().Record(scenario.Submission()).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var duplicate = scenario.CreateRecordingService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(duplicate.Succeeded);
        var expectedType = method == TypeOfPayment.Cash
            ? BankAccountTransactionType.CashPaymentReceipt
            : BankAccountTransactionType.TransferPaymentReceipt;
        Assert.Single(await scenario.TransactionsAsync(expectedType));
        Assert.Equal(LedgerPaymentScenario.InitialBalance + LedgerPaymentScenario.Amount,
            await scenario.AccountValueAsync());
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task Recording_WhenPersistenceFails_LeavesNoLedgerEvidence(TypeOfPayment method)
    {
        var failure = new FailingSaveChangesInterceptor();
        await using var scenario = await LedgerPaymentScenario.CreateAsync(method, failure);
        failure.FailOnNextSave();

        Assert.Throws<TestPersistenceException>(() =>
            scenario.CreateRecordingService().Record(scenario.Submission()));
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Equal(LedgerPaymentScenario.InitialBalance, await scenario.AccountValueAsync());
        Assert.Equal(State.PendingPayment, (await scenario.PaymentAsync()).State);
        Assert.Empty(await scenario.TransactionsAsync(BankAccountTransactionType.CashPaymentReceipt));
        Assert.Empty(await scenario.TransactionsAsync(BankAccountTransactionType.TransferPaymentReceipt));
        Assert.Equal(0, await scenario.MethodRecordCountAsync(method));
    }

    // ------------------------------------------------------------------
    // Cheque settlement (Step 34)
    // ------------------------------------------------------------------

    [Fact]
    public async Task ChequeSettlement_CreatesOneJournalAndOneMatchingLedgerTransaction()
    {
        await using var scenario = await LedgerPaymentScenario.CreateAsync(TypeOfPayment.Cheque);
        Assert.True(scenario.RecordCheque().Succeeded);
        Assert.True(scenario.SubmitToBank().Succeeded);
        var balanceBefore = await scenario.AccountValueAsync();

        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = LedgerPaymentScenario.ClearanceDate;
        Assert.True(scenario.ChequeService().MarkWithdrawn(operation).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var journal = await scenario.Database.Context.ChequeSettlementJournals.AsNoTracking()
            .SingleAsync();
        var transaction = Assert.Single(
            await scenario.TransactionsAsync(BankAccountTransactionType.ChequeClearance));
        Assert.Equal(BankAccountTransactionDirection.Credit, transaction.Direction);
        Assert.Equal(journal.Id, transaction.ChequeSettlementJournalId);
        Assert.Equal(journal.PaymentId, transaction.PaymentId);
        Assert.Equal(journal.ChequeId, transaction.ChequeId);
        Assert.Equal(journal.BankAccountId, transaction.BankAccountId);
        Assert.Equal(journal.Amount, transaction.Amount);
        Assert.Equal(journal.SettlementDate, transaction.TransactionDate);
        Assert.Equal(balanceBefore, transaction.BalanceBefore);
        Assert.Equal(balanceBefore + journal.Amount, transaction.BalanceAfter);
        Assert.True(journal.RequiresBankAccountTransaction);
        Assert.Null(transaction.FinancialReconciliationExecutionId);

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context)
            .EvaluateAsync(scenario.AccountId);
        Assert.True(integrity!.IsHealthy);
    }

    [Fact]
    public async Task DuplicateChequeSettlement_CreatesNoSecondLedgerTransaction()
    {
        await using var scenario = await LedgerPaymentScenario.CreateAsync(TypeOfPayment.Cheque);
        Assert.True(scenario.RecordCheque().Succeeded);
        Assert.True(scenario.SubmitToBank().Succeeded);
        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = LedgerPaymentScenario.ClearanceDate;
        Assert.True(scenario.ChequeService().MarkWithdrawn(operation).Succeeded);

        var duplicate = scenario.ChequeService().MarkWithdrawn(operation);
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Equal(ChequeOperationStatus.InvalidTransition, duplicate.Status);
        Assert.Single(await scenario.TransactionsAsync(BankAccountTransactionType.ChequeClearance));
        Assert.Single(await scenario.Database.Context.ChequeSettlementJournals.ToListAsync());
        Assert.Equal(LedgerPaymentScenario.InitialBalance + LedgerPaymentScenario.Amount,
            await scenario.AccountValueAsync());
    }

    [Fact]
    public async Task ReturnedCheque_CreatesNoLedgerTransaction()
    {
        await using var scenario = await LedgerPaymentScenario.CreateAsync(TypeOfPayment.Cheque);
        Assert.True(scenario.RecordCheque().Succeeded);
        Assert.True(scenario.SubmitToBank().Succeeded);

        var operation = scenario.Workflow(ChequeWorkflowOperation.Return);
        operation.OperationDate = LedgerPaymentScenario.ReturnDate;
        operation.ReturnReason = "Insufficient funds";
        Assert.True(scenario.ChequeService().MarkReturned(operation).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Empty(await scenario.TransactionsAsync(BankAccountTransactionType.ChequeClearance));
        Assert.Empty(await scenario.TransactionsAsync(BankAccountTransactionType.ReconciliationChequePosting));
        Assert.Equal(LedgerPaymentScenario.InitialBalance, await scenario.AccountValueAsync());
        Assert.Equal(State.BouncePayment, (await scenario.PaymentAsync()).State);
        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context)
            .EvaluateAsync(scenario.AccountId);
        Assert.True(integrity!.IsHealthy);
    }

    [Fact]
    public async Task ChequeSettlement_WhenPersistenceFails_RollsBackJournalLedgerAndAccount()
    {
        var failure = new FailingSaveChangesInterceptor();
        await using var scenario = await LedgerPaymentScenario.CreateAsync(TypeOfPayment.Cheque, failure);
        Assert.True(scenario.RecordCheque().Succeeded);
        Assert.True(scenario.SubmitToBank().Succeeded);
        failure.FailOnNextSave();

        var operation = scenario.Workflow(ChequeWorkflowOperation.Withdraw);
        operation.OperationDate = LedgerPaymentScenario.ClearanceDate;
        Assert.Throws<TestPersistenceException>(() => scenario.ChequeService().MarkWithdrawn(operation));
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Equal(LedgerPaymentScenario.InitialBalance, await scenario.AccountValueAsync());
        Assert.Equal(State.PendingPayment, (await scenario.PaymentAsync()).State);
        Assert.Equal(ChequeStatus.SentToBank, (await scenario.ChequeAsync()).Status);
        Assert.Empty(await scenario.Database.Context.ChequeSettlementJournals.ToListAsync());
        Assert.Empty(await scenario.TransactionsAsync(BankAccountTransactionType.ChequeClearance));
    }

    // ------------------------------------------------------------------
    // Expenses (Step 36)
    // ------------------------------------------------------------------

    [Fact]
    public async Task ExpenseClearAndReversal_CreateMatchingImmutableLedgerEntries()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seed = await SeedExpenseAsync(database);
        var service = CreateExpenseService(database);
        var balanceBefore = await AccountValueAsync(database, seed.AccountId);

        var cleared = service.Clear(new ClearExpenseOperationViewModel
        {
            Id = seed.ExpenseId,
            Version = seed.ExpenseVersion,
            BankAccountId = seed.AccountId
        });
        Assert.True(cleared.Succeeded, cleared.Error);
        database.Context.ChangeTracker.Clear();

        var debit = Assert.Single(await TransactionsAsync(
            database, seed.AccountId, BankAccountTransactionType.ExpensePayment));
        Assert.Equal(BankAccountTransactionDirection.Debit, debit.Direction);
        Assert.Equal(100m, debit.Amount);
        Assert.Equal(balanceBefore, debit.BalanceBefore);
        Assert.Equal(balanceBefore - 100m, debit.BalanceAfter);
        Assert.Equal(seed.ExpenseId, debit.ExpenseId);
        Assert.Equal(new DateTime(2026, 4, 15), debit.TransactionDate);

        var duplicateClear = service.Clear(new ClearExpenseOperationViewModel
        {
            Id = seed.ExpenseId,
            Version = CurrentExpenseVersion(database, seed.ExpenseId),
            BankAccountId = seed.AccountId
        });
        Assert.Equal(ExpenseOperationStatus.AlreadyPaid, duplicateClear.Status);
        Assert.Single(await TransactionsAsync(
            database, seed.AccountId, BankAccountTransactionType.ExpensePayment));

        var reversed = service.Unclear(new UnclearExpenseOperationViewModel
        {
            Id = seed.ExpenseId,
            Version = CurrentExpenseVersion(database, seed.ExpenseId)
        });
        Assert.True(reversed.Succeeded, reversed.Error);
        database.Context.ChangeTracker.Clear();

        var credit = Assert.Single(await TransactionsAsync(
            database, seed.AccountId, BankAccountTransactionType.ExpenseReversal));
        Assert.Equal(BankAccountTransactionDirection.Credit, credit.Direction);
        Assert.Equal(100m, credit.Amount);
        Assert.Equal(balanceBefore - 100m, credit.BalanceBefore);
        Assert.Equal(balanceBefore, credit.BalanceAfter);
        Assert.Equal(seed.ExpenseId, credit.ExpenseId);

        // The original debit remains untouched and the account returns to baseline.
        var persistedDebit = Assert.Single(await TransactionsAsync(
            database, seed.AccountId, BankAccountTransactionType.ExpensePayment));
        Assert.Equal(debit.Id, persistedDebit.Id);
        Assert.Equal(debit.BalanceAfter, persistedDebit.BalanceAfter);
        Assert.Equal(balanceBefore, await AccountValueAsync(database, seed.AccountId));

        var duplicateReversal = service.Unclear(new UnclearExpenseOperationViewModel
        {
            Id = seed.ExpenseId,
            Version = CurrentExpenseVersion(database, seed.ExpenseId)
        });
        Assert.Equal(ExpenseOperationStatus.AlreadyPending, duplicateReversal.Status);
        Assert.Single(await TransactionsAsync(
            database, seed.AccountId, BankAccountTransactionType.ExpenseReversal));

        var integrity = await new BankAccountLedgerIntegrityService(database.Context)
            .EvaluateAsync(seed.AccountId);
        Assert.True(integrity!.IsHealthy);
    }

    [Fact]
    public async Task ExpenseClear_WhenPersistenceFails_RollsBackAccountAndLedger()
    {
        var failure = new FailingSaveChangesInterceptor();
        await using var database = await SqliteTestDatabase.CreateAsync([failure]);
        var seed = await SeedExpenseAsync(database);
        failure.FailOnNextSave();

        Assert.Throws<TestPersistenceException>(() => CreateExpenseService(database)
            .Clear(new ClearExpenseOperationViewModel
            {
                Id = seed.ExpenseId,
                Version = seed.ExpenseVersion,
                BankAccountId = seed.AccountId
            }));
        database.Context.ChangeTracker.Clear();

        Assert.Equal(1_000m, await AccountValueAsync(database, seed.AccountId));
        Assert.Empty(await TransactionsAsync(database, seed.AccountId, BankAccountTransactionType.ExpensePayment));
        Assert.False((await database.Context.Expenses.FindAsync(seed.ExpenseId))!.IsDone);
    }

    // ------------------------------------------------------------------
    // Salary and Installment (Step 18 - active workflows stay ledger-integrated)
    // ------------------------------------------------------------------

    [Fact]
    public async Task SalaryClear_CreatesExactlyOneDebitLedgerTransaction()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Salary Owner");
        database.Context.Owners.Add(owner);
        await database.Context.SaveChangesAsync();
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Salary Account",
            AccountValue = 5_000m,
        });
        database.Context.BankAccounts.Add(account);
        var employee = TestDataBuilder.Audit(new Employee
        {
            Name = "Ledger Employee",
            Salary = 700m,
            PhoneNumber = "000",
            Type = EmployeeType.General
        });
        database.Context.Employees.Add(employee);
        await database.Context.SaveChangesAsync();
        var salaryDate = new DateTime(2026, 4, 25);
        var salary = TestDataBuilder.Audit(new Salaries
        {
            EmployeeId = employee.Id,
            Percentage = 100m,
            Ammount = 700m,
            BankAccountsId = account.Id,
            State = "Pending",
            Date = salaryDate
        });
        database.Context.Salaries.Add(salary);
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();

        var service = new SalaryManagerService(database.UnitOfWork, new FixedCurrentUser());
        var cleared = service.ClearSalary(employee.Id, salaryDate);
        database.Context.ChangeTracker.Clear();

        Assert.Single(cleared);
        var transaction = Assert.Single(await TransactionsAsync(
            database, account.Id, BankAccountTransactionType.SalaryPayment));
        Assert.Equal(BankAccountTransactionDirection.Debit, transaction.Direction);
        Assert.Equal(700m, transaction.Amount);
        Assert.Equal(5_000m, transaction.BalanceBefore);
        Assert.Equal(4_300m, transaction.BalanceAfter);
        Assert.Equal(salary.Id, transaction.SalaryId);
        Assert.Equal(salaryDate, transaction.TransactionDate);
        Assert.Equal(4_300m, await AccountValueAsync(database, account.Id));

        // A repeated clear finds no pending salary and posts nothing new.
        Assert.Empty(service.ClearSalary(employee.Id, salaryDate));
        database.Context.ChangeTracker.Clear();
        Assert.Single(await TransactionsAsync(database, account.Id, BankAccountTransactionType.SalaryPayment));
        Assert.Equal(4_300m, await AccountValueAsync(database, account.Id));
    }

    // ------------------------------------------------------------------
    // Ledger integrity (Step 37)
    // ------------------------------------------------------------------

    [Fact]
    public async Task Integrity_MissingBaseline_IsCriticalConflict()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var ownerId = await SeedOwnerAsync(database);
        await database.Context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO BankAccount (AccountName, AccountValue, CreateDate, IsDeleted, CreatedByUser, UpdatedByUser, Version)
            VALUES ('No Baseline Account', 250, '2026-01-01 00:00:00', 0, {0}, {0}, {1});
            """,
            TestDataBuilder.AuditUserId, Guid.NewGuid().ToString().ToUpperInvariant());
        var accountId = await database.Context.BankAccounts.AsNoTracking()
            .Where(item => item.AccountName == "No Baseline Account")
            .Select(item => item.Id)
            .SingleAsync();
        database.Context.ChangeTracker.Clear();

        var integrity = await new BankAccountLedgerIntegrityService(database.Context)
            .EvaluateAsync(accountId);

        Assert.Equal(BankAccountLedgerIntegrityStatus.CriticalConflict, integrity!.Status);
        Assert.Contains(integrity.Issues, issue => issue.Code == "BASELINE_MISSING");
    }

    [Fact]
    public async Task Integrity_BrokenChainAndFinalMismatch_AreCriticalConflict()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seed = await SeedExpenseAsync(database);

        // A row with valid per-row arithmetic that does not continue the chain.
        await database.Context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO BankAccountTransaction
                (BankAccountId, TransactionType, Direction, Amount, BalanceBefore, BalanceAfter,
                 TransactionDate, Description, ExpenseId, CreateDate, IsDeleted, CreatedByUser, UpdatedByUser)
            VALUES ({0}, 20, 2, 10, 999, 989,
                    '2026-08-23 00:00:00', 'broken chain', {1}, '2026-08-23 00:00:00', 0, {2}, {2});
            """,
            seed.AccountId, seed.ExpenseId, TestDataBuilder.AuditUserId);
        database.Context.ChangeTracker.Clear();

        var integrity = await new BankAccountLedgerIntegrityService(database.Context)
            .EvaluateAsync(seed.AccountId);

        Assert.Equal(BankAccountLedgerIntegrityStatus.CriticalConflict, integrity!.Status);
        Assert.Contains(integrity.Issues, issue => issue.Code == "BALANCE_CHAIN_BROKEN");
        Assert.Contains(integrity.Issues, issue => issue.Code == "FINAL_BALANCE_MISMATCH");
    }

    [Fact]
    public async Task Integrity_FinalBalanceMismatch_IsCriticalConflict()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var ownerId = await SeedOwnerAsync(database);
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Mismatch Account",
            AccountValue = 800m,
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();

        await database.Context.Database.ExecuteSqlRawAsync(
            "UPDATE BankAccount SET AccountValue = AccountValue + 1 WHERE Id = {0}", account.Id);
        database.Context.ChangeTracker.Clear();

        var integrity = await new BankAccountLedgerIntegrityService(database.Context)
            .EvaluateAsync(account.Id);

        Assert.Equal(BankAccountLedgerIntegrityStatus.CriticalConflict, integrity!.Status);
        Assert.Contains(integrity.Issues, issue => issue.Code == "FINAL_BALANCE_MISMATCH");
    }

    [Fact]
    public async Task Integrity_MissingRequiredPosting_IsCriticalConflict()
    {
        await using var scenario = await LedgerPaymentScenario.CreateAsync(
            TypeOfPayment.Cash, state: State.ClearPayment, includeMethod: true);
        // Mark the pre-existing Cash as a post-ledger posting without evidence.
        var payment = await scenario.PaymentAsync();
        await scenario.Database.Context.Database.ExecuteSqlRawAsync(
            "UPDATE Cash SET RequiresBankAccountTransaction = 1 WHERE Id = {0}", payment.CashId!.Value);
        scenario.Database.Context.ChangeTracker.Clear();

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context)
            .EvaluateAsync(scenario.AccountId);

        Assert.Equal(BankAccountLedgerIntegrityStatus.CriticalConflict, integrity!.Status);
        Assert.Contains(integrity.Issues, issue => issue.Code == "KNOWN_POSTING_MISSING");
    }

    [Fact]
    public async Task Integrity_SourceAmountMismatch_IsDetected()
    {
        await using var scenario = await LedgerPaymentScenario.CreateAsync(TypeOfPayment.Cash);
        Assert.True(scenario.CreateRecordingService().Record(scenario.Submission()).Succeeded);

        await scenario.Database.Context.Database.ExecuteSqlRawAsync(
            "UPDATE Payment SET Amount = Amount + 5 WHERE Id = {0}", scenario.PaymentId);
        scenario.Database.Context.ChangeTracker.Clear();

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context)
            .EvaluateAsync(scenario.AccountId);

        Assert.Equal(BankAccountLedgerIntegrityStatus.CriticalConflict, integrity!.Status);
        Assert.Contains(integrity.Issues, issue => issue.Code == "SOURCE_MISMATCH");
    }

    [Fact]
    public async Task Integrity_DuplicateSourceTransaction_IsPreventedByDatabase()
    {
        await using var scenario = await LedgerPaymentScenario.CreateAsync(TypeOfPayment.Cash);
        Assert.True(scenario.CreateRecordingService().Record(scenario.Submission()).Succeeded);
        var payment = await scenario.PaymentAsync();

        await Assert.ThrowsAsync<SqliteException>(() =>
            scenario.Database.Context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO BankAccountTransaction
                    (BankAccountId, TransactionType, Direction, Amount, BalanceBefore, BalanceAfter,
                     TransactionDate, Description, PaymentId, CashId, CreateDate, IsDeleted, CreatedByUser, UpdatedByUser)
                VALUES ({0}, 10, 1, 5, 6000, 6005,
                        '2026-08-23 00:00:00', 'duplicate cash source', {1}, {2}, '2026-08-23 00:00:00', 0, {3}, {3});
                """,
                scenario.AccountId, scenario.PaymentId, payment.CashId!.Value,
                TestDataBuilder.AuditUserId));
    }

    // ------------------------------------------------------------------
    // Append-only protection (Step 38)
    // ------------------------------------------------------------------

    [Fact]
    public async Task Transaction_UpdateDeleteAndSoftDelete_AreRejected()
    {
        await using var scenario = await LedgerPaymentScenario.CreateAsync(TypeOfPayment.Cash);
        Assert.True(scenario.CreateRecordingService().Record(scenario.Submission()).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var tracked = await scenario.Database.Context.BankAccountTransactions
            .SingleAsync(item => item.TransactionType == BankAccountTransactionType.CashPaymentReceipt);
        tracked.Description = "tampered";
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Database.Context.SaveChangesAsync());
        scenario.Database.Context.ChangeTracker.Clear();

        var toDelete = await scenario.Database.Context.BankAccountTransactions
            .SingleAsync(item => item.TransactionType == BankAccountTransactionType.CashPaymentReceipt);
        scenario.Database.Context.Remove(toDelete);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Database.Context.SaveChangesAsync());
        scenario.Database.Context.ChangeTracker.Clear();

        var persisted = await scenario.Database.Context.BankAccountTransactions.AsNoTracking()
            .SingleAsync(item => item.TransactionType == BankAccountTransactionType.CashPaymentReceipt);
        Assert.Equal(LedgerPaymentScenario.Amount, persisted.Amount);

        var baseline = await scenario.Database.Context.BankAccountLedgerBaselines
            .SingleAsync(item => item.BankAccountId == scenario.AccountId);
        baseline.OpeningBalance = 1m;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Database.Context.SaveChangesAsync());
        scenario.Database.Context.ChangeTracker.Clear();

        var baselineToDelete = await scenario.Database.Context.BankAccountLedgerBaselines
            .SingleAsync(item => item.BankAccountId == scenario.AccountId);
        scenario.Database.Context.Remove(baselineToDelete);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Database.Context.SaveChangesAsync());
    }

    [Fact]
    public async Task ParentSource_CannotBeDeletedWhileLedgerReferencesIt()
    {
        await using var scenario = await LedgerPaymentScenario.CreateAsync(TypeOfPayment.Cash);
        Assert.True(scenario.CreateRecordingService().Record(scenario.Submission()).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var payment = await scenario.Database.Context.Payments
            .SingleAsync(item => item.Id == scenario.PaymentId);
        scenario.Database.Context.Remove(payment);
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            scenario.Database.Context.SaveChangesAsync());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Single(await scenario.TransactionsAsync(BankAccountTransactionType.CashPaymentReceipt));
    }

    [Fact]
    public void LedgerRepository_And_Controller_ExposeNoMutationSurface()
    {
        var repositoryMethods = typeof(Repositories.BankAccountTransactions.Interfaces.IBankAccountTransactionRepository)
            .GetMethods()
            .Select(method => method.Name)
            .OrderBy(name => name)
            .ToArray();
        Assert.Equal(["Add", "AddBaseline", "Exists"], repositoryMethods);

        var controller = typeof(Controllers.BankAccount.BankAccountController);
        var ledgerActions = controller
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.Name.Contains("Transaction") || method.Name.Contains("Ledger"))
            .ToList();
        Assert.NotEmpty(ledgerActions);
        Assert.All(ledgerActions, method =>
        {
            Assert.Null(method.GetCustomAttribute<HttpPostAttribute>());
            Assert.Null(method.GetCustomAttribute<HttpPutAttribute>());
            Assert.Null(method.GetCustomAttribute<HttpDeleteAttribute>());
        });
    }

    // ------------------------------------------------------------------
    // Legacy compatibility (Step 40)
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task LegacyCollectedPayment_WithoutLedgerProvenance_RemainsValidAndUnflagged(
        TypeOfPayment method)
    {
        await using var scenario = await LedgerPaymentScenario.CreateAsync(
            method,
            state: State.ClearPayment,
            includeMethod: true,
            workflow: null);

        var evaluation = (await new PaymentFinancialCollectionEvaluator(scenario.Database.Context)
            .EvaluateManyAsync([scenario.PaymentId]))[scenario.PaymentId];
        Assert.Equal(FinancialCollectionStatus.Collected, evaluation.Status);

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context)
            .EvaluateAsync(scenario.AccountId);
        Assert.True(integrity!.IsHealthy);
        Assert.DoesNotContain(integrity.Issues, issue => issue.Code == "KNOWN_POSTING_MISSING");

        var payment = await scenario.PaymentAsync();
        Assert.Null(payment.WorkflowGeneration);
        Assert.Equal(State.ClearPayment, payment.State);
    }

    // ------------------------------------------------------------------
    // Shared helpers
    // ------------------------------------------------------------------

    private static async Task<int> SeedOwnerAsync(SqliteTestDatabase database)
    {
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Ledger Owner");
        database.Context.Owners.Add(owner);
        await database.Context.SaveChangesAsync();
        return owner.Id;
    }

    private static BankAccountServiceManager CreateAccountService(SqliteTestDatabase database) => new(
        database.UnitOfWork,
        new FixedCurrentUser(),
        new BankAccountSelectionService(database.Context),
        database.Context);

    private static ExpenseOperationsService CreateExpenseService(SqliteTestDatabase database) => new(
        database.UnitOfWork,
        new FakeFileStorageService(),
        NullLogger<ExpenseOperationsService>.Instance);

    private static Guid CurrentExpenseVersion(SqliteTestDatabase database, int expenseId) =>
        database.Context.Expenses.AsNoTracking()
            .Single(item => item.Id == expenseId).Version;

    private static async Task<decimal> AccountValueAsync(SqliteTestDatabase database, int accountId) =>
        (await database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(item => item.Id == accountId)).AccountValue;

    private static async Task<List<BankAccountTransaction>> TransactionsAsync(
        SqliteTestDatabase database,
        int accountId,
        BankAccountTransactionType type) =>
        await database.Context.BankAccountTransactions.AsNoTracking()
            .Where(item => item.BankAccountId == accountId && item.TransactionType == type)
            .ToListAsync();

    private static async Task<(int ExpenseId, Guid ExpenseVersion, int AccountId)> SeedExpenseAsync(
        SqliteTestDatabase database)
    {
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var owner = TestDataBuilder.Owner(null!, "Expense Owner");
        owner.ApplicationUserId = null;
        var project = TestDataBuilder.Project("Expense Ledger Project");
        var supplier = TestDataBuilder.Supplier();
        var serviceType = TestDataBuilder.ServiceType();
        database.Context.AddRange(owner, project, supplier, serviceType);
        await database.Context.SaveChangesAsync();
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Expense Ledger Account",
            AccountValue = 1_000m
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();
        project.BankAccountsId = account.Id;
        await database.Context.SaveChangesAsync();
        var request = TestDataBuilder.Request(project.Id, null, supplier.Id, serviceType.Id);
        database.Context.Requests.Add(request);
        await database.Context.SaveChangesAsync();
        var expense = TestDataBuilder.Expense(request.Id, 100m, isDone: false);
        database.Context.Expenses.Add(expense);
        await database.Context.SaveChangesAsync();
        var version = expense.Version;
        database.Context.ChangeTracker.Clear();
        return (expense.Id, version, account.Id);
    }

    private sealed class LedgerPaymentScenario : IAsyncDisposable
    {
        public const decimal InitialBalance = 5_000m;
        public const decimal Amount = 1_000m;
        public static readonly DateTime DueDate = new(2026, 2, 1);
        public static readonly DateTime ReceivedDate = new(2026, 2, 10);
        public static readonly DateTime SubmissionDate = new(2026, 2, 12);
        public static readonly DateTime ClearanceDate = new(2026, 2, 15);
        public static readonly DateTime ReturnDate = new(2026, 2, 16);

        private LedgerPaymentScenario(SqliteTestDatabase database, TypeOfPayment method)
        {
            Database = database;
            Method = method;
        }

        public SqliteTestDatabase Database { get; }
        public TypeOfPayment Method { get; }
        public int AccountId { get; private set; }
        public int PaymentId { get; private set; }
        public int ChequeId { get; private set; }
        public Guid PaymentVersion { get; private set; }

        public static async Task<LedgerPaymentScenario> CreateAsync(
            TypeOfPayment method,
            IInterceptor? interceptor = null,
            State state = State.PendingPayment,
            bool includeMethod = false,
            PaymentWorkflowGeneration? workflow = PaymentWorkflowGeneration.V2)
        {
            var database = await SqliteTestDatabase.CreateAsync(
                interceptor == null ? null : [interceptor]);
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Ledger Payment Owner");
            database.Context.Owners.Add(owner);
            await database.Context.SaveChangesAsync();
            var isCash = method == TypeOfPayment.Cash;
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = isCash ? "Ledger Cash Box" : "Ledger Collection Account",
                AccountType = isCash ? PropertyAccountType.Cash : PropertyAccountType.Bank,
                AccountValue = InitialBalance,
            });
            database.Context.BankAccounts.Add(account);

            BankAccounts? primaryBank = null;
            if (isCash)
            {
                primaryBank = TestDataBuilder.Audit(new BankAccounts
                {
                    AccountName = "Ledger Primary Bank",
                    AccountType = PropertyAccountType.Bank,
                    AccountValue = InitialBalance,
                });
                database.Context.BankAccounts.Add(primaryBank);
            }
            await database.Context.SaveChangesAsync();
            var project = TestDataBuilder.Project("Ledger Payment Project");
            project.OwnerId = owner.Id;
            project.BankAccountsId = isCash ? primaryBank!.Id : account.Id;
            var tenant = TestDataBuilder.Tenant("ledger");
            var deposit = TestDataBuilder.Deposit();
            database.Context.AddRange(project, tenant, deposit);
            await database.Context.SaveChangesAsync();
            if (isCash)
            {
                database.Context.PropertyBankAccounts.Add(TestDataBuilder.Audit(new PropertyBankAccount
                {
                    ProjectId = project.Id,
                    BankAccountId = account.Id,
                    AccountName = account.AccountName,
                    AccountType = PropertyAccountType.Cash,
                    RoutingRole = RoutingRole.CashCollection,
                    IsDefault = true,
                    IsActive = true
                }));
                await database.Context.SaveChangesAsync();
            }
            var unit = TestDataBuilder.Unit(project.Id, "LED-1", UnitState.Occupied);
            database.Context.Units.Add(unit);
            await database.Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(
                unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            contract.TypeOfPayment = method;
            database.Context.Contracts.Add(contract);
            await database.Context.SaveChangesAsync();

            var payment = TestDataBuilder.Payment(contract.Id, Amount, DueDate, state);
            payment.TypeOfPayment = method;
            payment.WorkflowGeneration = workflow;
            payment.Cash = null!;
            payment.CashId = null;
            payment.Transfer = null!;
            payment.TransferId = null;
            payment.Chqeue = null!;
            payment.ChqeueId = null;
            if (includeMethod)
            {
                if (method == TypeOfPayment.Cash)
                {
                    payment.Cash = TestDataBuilder.Audit(new Cash
                    {
                        Amount = Amount,
                        ReceivedDate = ReceivedDate,
                        BankStateAtt = string.Empty,
                        DepositRecAtt = string.Empty
                    });
                }
                else if (method == TypeOfPayment.BankTransfer)
                {
                    payment.Transfer = TestDataBuilder.Audit(new Transfer
                    {
                        Amount = Amount,
                        DateOfCollect = ReceivedDate,
                        TransferApprovalAtt = string.Empty,
                        BankStateAtt = string.Empty
                    });
                }
            }
            database.Context.Payments.Add(payment);
            await database.Context.SaveChangesAsync();
            database.Context.ChangeTracker.Clear();
            return new LedgerPaymentScenario(database, method)
            {
                AccountId = account.Id,
                PaymentId = payment.Id,
                PaymentVersion = payment.Version
            };
        }

        public PaymentRecordingService CreateRecordingService() => new(
            Database.UnitOfWork,
            new FakeFileStorageService(),
            new FixedCurrentUser(),
            NullLogger<PaymentRecordingService>.Instance);

        public ChequeManagerService ChequeService() => new(
            Database.UnitOfWork,
            new FixedCurrentUser(),
            new BankAccountSelectionService(Database.Context));

        public ViewPaymentViewModel Submission() => new()
        {
            Id = PaymentId,
            Version = PaymentVersion,
            Amount = Amount,
            TypeOfPayment = Method,
            Notes = "received",
            Cash = Method == TypeOfPayment.Cash
                ? new ViewCashViewModel
                {
                    Amount = Amount,
                    ReceivedDate = ReceivedDate,
                    DateInsideAccount = ReceivedDate
                }
                : null,
            Transfer = Method == TypeOfPayment.BankTransfer
                ? new ViewTransferViewModel { Amount = Amount, DateOfCollect = ReceivedDate }
                : null,
            Chqeue = Method == TypeOfPayment.Cheque
                ? new ViewChequeViewModel
                {
                    Amount = Amount,
                    ReceivedDate = ReceivedDate,
                    BankName = "Ledger Bank",
                    ChequeNo = "LEDGER-CH-1"
                }
                : null
        };

        public PaymentOperationResult RecordCheque()
        {
            var result = CreateRecordingService().Record(Submission());
            if (result.Succeeded)
            {
                Database.Context.ChangeTracker.Clear();
                var payment = Database.Context.Payments.AsNoTracking()
                    .Single(item => item.Id == PaymentId);
                PaymentVersion = payment.Version;
                ChequeId = payment.ChqeueId!.Value;
            }
            return result;
        }

        public ChequeBankBatchOperationResult SubmitToBank()
        {
            Database.Context.ChangeTracker.Clear();
            var cheque = Database.Context.Cheques.AsNoTracking()
                .Single(item => item.Id == ChequeId);
            return ChequeService().CreateBankBatch(new CreateChequeBankBatchViewModel
            {
                ChequeIds = [ChequeId],
                ChequeVersions = new Dictionary<int, Guid> { [ChequeId] = cheque.Version },
                BankAccountId = AccountId,
                SubmissionDate = SubmissionDate
            });
        }

        public ChequeWorkflowViewModel Workflow(ChequeWorkflowOperation operation)
        {
            Database.Context.ChangeTracker.Clear();
            return ChequeService().GetWorkflow(ChequeId, operation, DateTime.Today)!;
        }

        public Task<PaymentEntity> PaymentAsync() => Database.Context.Payments.AsNoTracking()
            .SingleAsync(item => item.Id == PaymentId);

        public Task<Cheque> ChequeAsync() => Database.Context.Cheques.AsNoTracking()
            .SingleAsync(item => item.Id == ChequeId);

        public async Task<decimal> AccountValueAsync() => (await Database.Context.BankAccounts
            .AsNoTracking().SingleAsync(item => item.Id == AccountId)).AccountValue;

        public async Task<List<BankAccountTransaction>> TransactionsAsync(
            BankAccountTransactionType type) =>
            await Database.Context.BankAccountTransactions.AsNoTracking()
                .Where(item => item.BankAccountId == AccountId && item.TransactionType == type)
                .ToListAsync();

        public async Task<int> MethodRecordCountAsync(TypeOfPayment method) => method switch
        {
            TypeOfPayment.Cash => await Database.Context.Cash.CountAsync(),
            TypeOfPayment.BankTransfer => await Database.Context.Transfers.CountAsync(),
            TypeOfPayment.Cheque => await Database.Context.Cheques.CountAsync(),
            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}
