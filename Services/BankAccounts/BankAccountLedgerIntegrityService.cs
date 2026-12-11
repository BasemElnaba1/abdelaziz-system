using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using Microsoft.EntityFrameworkCore;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;
using ExpenseEntity = HossamFullAuth.Models.Entities.Expenses;
using InstallmentEntity = HossamFullAuth.Models.Entities.Installment;

namespace HossamFullAuth.Services.Accounts;

public sealed class BankAccountLedgerIntegrityService(AppDbContext context)
    : IBankAccountLedgerIntegrityService
{
    public async Task<BankAccountLedgerIntegrityResult?> EvaluateAsync(
        int bankAccountId,
        CancellationToken cancellationToken = default) =>
        (await EvaluateManyAsync([bankAccountId], cancellationToken)).SingleOrDefault();

    public Task<IReadOnlyList<BankAccountLedgerIntegrityResult>> EvaluateAllAsync(
        CancellationToken cancellationToken = default) =>
        EvaluateManyAsync(null, cancellationToken);

    private async Task<IReadOnlyList<BankAccountLedgerIntegrityResult>> EvaluateManyAsync(
        IReadOnlyCollection<int>? accountIds,
        CancellationToken cancellationToken)
    {
        var accountQuery = context.BankAccounts.AsNoTracking();
        if (accountIds != null) accountQuery = accountQuery.Where(account => accountIds.Contains(account.Id));
        var accounts = await accountQuery.OrderBy(account => account.Id).ToListAsync(cancellationToken);
        if (accounts.Count == 0) return [];
        var ids = accounts.Select(account => account.Id).ToArray();
        var baselines = await context.BankAccountLedgerBaselines.AsNoTracking()
            .Where(item => ids.Contains(item.BankAccountId)).ToListAsync(cancellationToken);
        var transactions = await context.BankAccountTransactions.AsNoTracking()
            .Where(item => ids.Contains(item.BankAccountId))
            .OrderBy(item => item.BankAccountId).ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);

        var paymentIds = transactions.Where(item => item.PaymentId.HasValue)
            .Select(item => item.PaymentId!.Value).Distinct().ToArray();
        var expenseIds = transactions.Where(item => item.ExpenseId.HasValue)
            .Select(item => item.ExpenseId!.Value).Distinct().ToArray();
        var salaryIds = transactions.Where(item => item.SalaryId.HasValue)
            .Select(item => item.SalaryId!.Value).Distinct().ToArray();
        var installmentIds = transactions.Where(item => item.InstallmentId.HasValue)
            .Select(item => item.InstallmentId!.Value).Distinct().ToArray();
        var chequeSettlementIds = transactions.Where(item => item.ChequeSettlementId.HasValue)
            .Select(item => item.ChequeSettlementId!.Value).Distinct().ToArray();
        var paymentTransactionIds = transactions.Where(item => item.PaymentTransactionId.HasValue)
            .Select(item => item.PaymentTransactionId!.Value).Distinct().ToArray();
        var accountTransferIds = transactions.Where(item => item.AccountTransferId.HasValue)
            .Select(item => item.AccountTransferId!.Value).Distinct().ToArray();

        var cashBoxLinks = await context.PropertyBankAccounts.AsNoTracking()
            .Where(item => !item.IsDeleted
                           && item.IsActive
                           && item.RoutingRole == RoutingRole.CashCollection
                           && ids.Contains(item.BankAccountId))
            .Select(item => new { item.ProjectId, item.BankAccountId })
            .ToListAsync(cancellationToken);
        var cashBoxByProject = cashBoxLinks
            .GroupBy(item => item.ProjectId)
            .ToDictionary(group => group.Key, group => group.First().BankAccountId);
        var cashBoxProjectIds = cashBoxByProject.Keys.ToArray();

        var payments = await context.Payments.AsNoTracking()
            .Include(item => item.Cash).Include(item => item.Transfer).Include(item => item.Chqeue)
            .Include(item => item.Contract).ThenInclude(item => item.Unit).ThenInclude(item => item.Project)
            .Where(item => paymentIds.Contains(item.Id)
                           || (item.Cash != null && item.Cash.RequiresBankAccountTransaction
                               || item.Transfer != null && item.Transfer.RequiresBankAccountTransaction)
                           && ((item.TargetAccountId.HasValue && ids.Contains(item.TargetAccountId.Value))
                               || (!item.TargetAccountId.HasValue
                                   && item.Contract != null
                                   && item.Contract.Unit != null
                                   && item.Contract.Unit.Project != null
                                   && ((item.Contract.Unit.Project.BankAccountsId.HasValue
                                        && ids.Contains(item.Contract.Unit.Project.BankAccountsId.Value))
                                       || (item.Cash != null && cashBoxProjectIds.Contains(item.Contract.Unit.ProjectId))))))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var journals = await context.ChequeSettlementJournals.AsNoTracking()
            .Where(item => item.RequiresBankAccountTransaction && ids.Contains(item.BankAccountId))
            .ToListAsync(cancellationToken);
        var expenses = await context.Expenses.AsNoTracking()
            .Where(item => item.RequiresBankAccountTransaction
                           && (ids.Contains(item.BankAccountsId ?? -1) || expenseIds.Contains(item.Id)))
            .ToListAsync(cancellationToken);
        var salaries = await context.Salaries.AsNoTracking()
            .Where(item => item.RequiresBankAccountTransaction && ids.Contains(item.BankAccountsId))
            .ToListAsync(cancellationToken);
        var installments = await context.Installments.AsNoTracking()
            .Where(item => item.RequiresBankAccountTransaction && ids.Contains(item.BankAccountsId))
            .ToListAsync(cancellationToken);
        var chequeSettlements = await context.ChequeSettlements.AsNoTracking()
            .Where(item => !item.IsDeleted
                           && ((item.RequiresBankAccountTransaction
                                && item.TargetBankAccountId.HasValue
                                && ids.Contains(item.TargetBankAccountId.Value))
                               || chequeSettlementIds.Contains(item.Id)))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var paymentTransactions = await context.PaymentTransactions.AsNoTracking()
            .Include(item => item.PropertyBankAccount)
            .Where(item => !item.IsDeleted
                           && ((item.RequiresBankAccountTransaction
                                && item.PropertyBankAccount != null
                                && ids.Contains(item.PropertyBankAccount.BankAccountId))
                               || paymentTransactionIds.Contains(item.Id)))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var accountTransfers = await context.AccountTransfers.AsNoTracking()
            .Where(item => !item.IsDeleted
                           && (ids.Contains(item.FromAccountId)
                               || ids.Contains(item.ToAccountId)
                               || accountTransferIds.Contains(item.Id)))
            .ToDictionaryAsync(item => item.Id, cancellationToken);

        return accounts.Select(account => Evaluate(
                account,
                baselines.Where(item => item.BankAccountId == account.Id).ToList(),
                transactions.Where(item => item.BankAccountId == account.Id).ToList(),
                payments,
                journals,
                expenses,
                salaries,
                installments,
                chequeSettlements,
                paymentTransactions,
                accountTransfers,
                cashBoxByProject))
            .ToList();
    }

    private static BankAccountLedgerIntegrityResult Evaluate(
        BankAccounts account,
        IReadOnlyList<BankAccountLedgerBaseline> baselines,
        IReadOnlyList<BankAccountTransaction> transactions,
        IReadOnlyDictionary<int, PaymentEntity> payments,
        IReadOnlyList<ChequeSettlementJournal> journals,
        IReadOnlyList<ExpenseEntity> expenses,
        IReadOnlyList<Salaries> salaries,
        IReadOnlyList<InstallmentEntity> installments,
        IReadOnlyDictionary<int, ChequeSettlement> chequeSettlements,
        IReadOnlyDictionary<int, PaymentTransaction> paymentTransactions,
        IReadOnlyDictionary<int, AccountTransfer> accountTransfers,
        IReadOnlyDictionary<int, int> cashBoxByProject)
    {
        var issues = new List<BankAccountLedgerIntegrityIssue>();
        void Add(string code, string message)
        {
            if (issues.All(issue => issue.Code != code)) issues.Add(new(code, message));
        }

        if (baselines.Count == 0) Add("BASELINE_MISSING", "The account has no ledger activation baseline.");
        if (baselines.Count > 1) Add("BASELINE_DUPLICATE", "The account has duplicate ledger activation baselines.");
        decimal? reconstructed = baselines.Count == 1 ? baselines[0].OpeningBalance : null;
        foreach (var transaction in transactions.OrderBy(item => item.Id))
        {
            if (transaction.Amount <= 0)
                Add("AMOUNT_INVALID", "A ledger transaction has a non-positive amount.");
            var arithmetic = transaction.Direction == BankAccountTransactionDirection.Credit
                ? transaction.BalanceBefore + transaction.Amount
                : transaction.Direction == BankAccountTransactionDirection.Debit
                    ? transaction.BalanceBefore - transaction.Amount
                    : decimal.MinValue;
            if (arithmetic != transaction.BalanceAfter)
                Add("ARITHMETIC_MISMATCH", "A ledger transaction has invalid before/after arithmetic.");
            if (reconstructed.HasValue && transaction.BalanceBefore != reconstructed.Value)
                Add("BALANCE_CHAIN_BROKEN", "Ledger transactions do not form one continuous account chain.");
            reconstructed = transaction.BalanceAfter;
            ValidateSource(account, transaction, payments, expenses, salaries, installments, chequeSettlements, paymentTransactions, accountTransfers, Add);
        }

        if (reconstructed.HasValue && reconstructed.Value != account.AccountValue)
            Add("FINAL_BALANCE_MISMATCH", "The reconstructed ledger balance differs from AccountValue.");

        foreach (var payment in payments.Values)
        {
            int? paymentAccountId = payment.TargetAccountId;
            if (!paymentAccountId.HasValue)
            {
                var projId = payment.Contract?.Unit?.ProjectId;
                if (payment.Cash != null && projId.HasValue && cashBoxByProject.TryGetValue(projId.Value, out var cashBoxId))
                    paymentAccountId = cashBoxId;
                else
                    paymentAccountId = payment.Contract?.Unit?.Project?.BankAccountsId;
            }
            if (paymentAccountId != account.Id)
                continue;
            if (payment.Cash?.RequiresBankAccountTransaction == true
                && !transactions.Any(item => item.TransactionType == BankAccountTransactionType.CashPaymentReceipt
                                             && item.PaymentId == payment.Id && item.CashId == payment.Cash.Id))
                Add("KNOWN_POSTING_MISSING", "A post-ledger Cash collection is missing its account transaction.");
            if (payment.Transfer?.RequiresBankAccountTransaction == true
                && !transactions.Any(item => item.TransactionType == BankAccountTransactionType.TransferPaymentReceipt
                                             && item.PaymentId == payment.Id && item.TransferId == payment.Transfer.Id))
                Add("KNOWN_POSTING_MISSING", "A post-ledger Transfer collection is missing its account transaction.");
        }
        foreach (var journal in journals.Where(item => item.BankAccountId == account.Id))
            if (!transactions.Any(item => item.ChequeSettlementJournalId == journal.Id))
                Add("KNOWN_POSTING_MISSING", "A post-ledger Cheque settlement is missing its account transaction.");
        foreach (var expense in expenses.Where(item => item.BankAccountsId == account.Id))
            if (!transactions.Any(item => item.TransactionType == BankAccountTransactionType.ExpensePayment
                                          && item.ExpenseId == expense.Id))
                Add("KNOWN_POSTING_MISSING", "A post-ledger Expense payment is missing its account transaction.");
        foreach (var salary in salaries.Where(item => item.BankAccountsId == account.Id))
            if (!transactions.Any(item => item.TransactionType == BankAccountTransactionType.SalaryPayment
                                          && item.SalaryId == salary.Id))
                Add("KNOWN_POSTING_MISSING", "A post-ledger Salary payment is missing its account transaction.");
        foreach (var installment in installments.Where(item => item.BankAccountsId == account.Id))
            if (!transactions.Any(item => item.InstallmentId == installment.Id))
                Add("KNOWN_POSTING_MISSING", "A post-ledger Installment movement is missing its account transaction.");
        foreach (var settlement in chequeSettlements.Values.Where(item => item.RequiresBankAccountTransaction && item.TargetBankAccountId == account.Id))
            if (!transactions.Any(item => item.ChequeSettlementId == settlement.Id))
                Add("KNOWN_POSTING_MISSING", "A post-ledger Returned Cheque settlement is missing its account transaction.");
        foreach (var paymentTx in paymentTransactions.Values.Where(item => item.RequiresBankAccountTransaction && item.PropertyBankAccount?.BankAccountId == account.Id))
            if (!transactions.Any(item => item.PaymentTransactionId == paymentTx.Id))
                Add("KNOWN_POSTING_MISSING", "A post-ledger Payment transaction is missing its account transaction.");
        foreach (var transfer in accountTransfers.Values)
        {
            if (transfer.FromAccountId == account.Id)
            {
                if (!transactions.Any(item => item.TransactionType == BankAccountTransactionType.InternalTransferOut && item.AccountTransferId == transfer.Id))
                    Add("KNOWN_POSTING_MISSING", "An internal Cash-to-Bank transfer debit is missing its account transaction.");
                if (transfer.Status == AccountTransferStatus.Reversed
                    && !transactions.Any(item => item.TransactionType == BankAccountTransactionType.InternalTransferReversalIn && item.AccountTransferId == transfer.Id))
                    Add("KNOWN_POSTING_MISSING", "A reversed internal transfer credit is missing its account transaction.");
            }
            if (transfer.ToAccountId == account.Id)
            {
                if (!transactions.Any(item => item.TransactionType == BankAccountTransactionType.InternalTransferIn && item.AccountTransferId == transfer.Id))
                    Add("KNOWN_POSTING_MISSING", "An internal Cash-to-Bank transfer credit is missing its account transaction.");
                if (transfer.Status == AccountTransferStatus.Reversed
                    && !transactions.Any(item => item.TransactionType == BankAccountTransactionType.InternalTransferReversalOut && item.AccountTransferId == transfer.Id))
                    Add("KNOWN_POSTING_MISSING", "A reversed internal transfer debit is missing its account transaction.");
            }
        }

        var status = issues.Count == 0
            ? BankAccountLedgerIntegrityStatus.Healthy
            : issues.Any(issue => issue.Code is "BASELINE_MISSING" or "BASELINE_DUPLICATE"
                or "ARITHMETIC_MISMATCH" or "BALANCE_CHAIN_BROKEN" or "FINAL_BALANCE_MISMATCH"
                or "KNOWN_POSTING_MISSING" or "SOURCE_MISMATCH")
                ? BankAccountLedgerIntegrityStatus.CriticalConflict
                : BankAccountLedgerIntegrityStatus.ReviewRequired;
        return new(account.Id, account.AccountName, status, account.AccountValue, reconstructed,
            baselines.Count, transactions.Count, issues);
    }

    private static void ValidateSource(
        BankAccounts account,
        BankAccountTransaction transaction,
        IReadOnlyDictionary<int, PaymentEntity> payments,
        IReadOnlyList<ExpenseEntity> expenses,
        IReadOnlyList<Salaries> salaries,
        IReadOnlyList<InstallmentEntity> installments,
        IReadOnlyDictionary<int, ChequeSettlement> chequeSettlements,
        IReadOnlyDictionary<int, PaymentTransaction> paymentTransactions,
        IReadOnlyDictionary<int, AccountTransfer> accountTransfers,
        Action<string, string> add)
    {
        if (transaction.BankAccountId != account.Id)
            add("ACCOUNT_MISMATCH", "A ledger source references a different Bank Account.");
        if (transaction.ChequeSettlementId.HasValue)
        {
            var expectedChequeId = null as int?;
            if (!chequeSettlements.TryGetValue(transaction.ChequeSettlementId.Value, out var settlement)
                || settlement.Amount != transaction.Amount
                || settlement.PaymentId != transaction.PaymentId)
            {
                add("SOURCE_MISMATCH", "A Cheque settlement ledger source is missing or has a different amount.");
            }
            else
            {
                expectedChequeId = settlement.Method == ChequeSettlementMethod.ReplacementCheque
                    ? settlement.ReplacementChequeId
                    : settlement.ChequeId;
                if (expectedChequeId != transaction.ChequeId)
                    add("SOURCE_MISMATCH", "A Cheque settlement ledger source references a different cheque.");
            }
        }
        else if (transaction.PaymentId.HasValue
            && (!payments.TryGetValue(transaction.PaymentId.Value, out var payment)
                || payment.Amount != transaction.Amount))
            add("SOURCE_MISMATCH", "A Payment ledger source is missing or has a different amount.");
        if (transaction.ExpenseId.HasValue
            && expenses.All(item => item.Id != transaction.ExpenseId || item.Amount != transaction.Amount))
            add("SOURCE_MISMATCH", "An Expense ledger source is missing or has a different amount.");
        if (transaction.SalaryId.HasValue
            && salaries.All(item => item.Id != transaction.SalaryId || item.Ammount != transaction.Amount))
            add("SOURCE_MISMATCH", "A Salary ledger source is missing or has a different amount.");
        if (transaction.InstallmentId.HasValue
            && installments.All(item => item.Id != transaction.InstallmentId || item.Amount != transaction.Amount))
            add("SOURCE_MISMATCH", "An Installment ledger source is missing or has a different amount.");
        if (transaction.PaymentTransactionId.HasValue
            && (!paymentTransactions.TryGetValue(transaction.PaymentTransactionId.Value, out var paymentTx)
                || paymentTx.Amount != transaction.Amount))
            add("SOURCE_MISMATCH", "A PaymentTransaction ledger source is missing or has a different amount.");
        if (transaction.AccountTransferId.HasValue
            && (!accountTransfers.TryGetValue(transaction.AccountTransferId.Value, out var transfer)
                || transfer.Amount != transaction.Amount
                || (transfer.FromAccountId != account.Id && transfer.ToAccountId != account.Id)))
            add("SOURCE_MISMATCH", "An AccountTransfer ledger source is missing, mismatched, or references a different account.");
    }
}
