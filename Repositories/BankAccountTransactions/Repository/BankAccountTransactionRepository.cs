using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.BankAccountTransactions.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Repositories.BankAccountTransactions.Repository;

public sealed class BankAccountTransactionRepository(DbContext context)
    : IBankAccountTransactionRepository
{
    private readonly DbSet<BankAccountTransaction> _transactions = context.Set<BankAccountTransaction>();
    private readonly DbSet<BankAccountLedgerBaseline> _baselines = context.Set<BankAccountLedgerBaseline>();

    public void Add(BankAccountTransaction transaction) => _transactions.Add(transaction);
    public void AddBaseline(BankAccountLedgerBaseline baseline) => _baselines.Add(baseline);

    public bool Exists(BankAccountTransactionType type, int sourceId) => type switch
    {
        BankAccountTransactionType.CashPaymentReceipt =>
            _transactions.Any(item => item.TransactionType == type && item.CashId == sourceId),
        BankAccountTransactionType.TransferPaymentReceipt =>
            _transactions.Any(item => item.TransactionType == type && item.TransferId == sourceId),
        BankAccountTransactionType.ChequeClearance =>
            _transactions.Any(item => item.TransactionType == type && item.ChequeSettlementJournalId == sourceId),
        BankAccountTransactionType.ReconciliationChequePosting =>
            _transactions.Any(item => item.TransactionType == type && item.FinancialReconciliationExecutionId == sourceId),
        BankAccountTransactionType.ExpensePayment or BankAccountTransactionType.ExpenseReversal =>
            _transactions.Any(item => item.TransactionType == type && item.ExpenseId == sourceId),
        BankAccountTransactionType.SalaryPayment =>
            _transactions.Any(item => item.TransactionType == type && item.SalaryId == sourceId),
        BankAccountTransactionType.InstallmentPayment
            or BankAccountTransactionType.InstallmentTransferDebit
            or BankAccountTransactionType.InstallmentTransferCredit =>
            _transactions.Any(item => item.TransactionType == type && item.InstallmentId == sourceId),
        BankAccountTransactionType.OpeningBalance =>
            _transactions.Any(item => item.TransactionType == type && item.BankAccountId == sourceId),
        _ => false
    };
}
