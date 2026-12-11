using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Account;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Accounts;

public sealed class BankAccountLedgerQueryService(
    AppDbContext context,
    IBankAccountLedgerIntegrityService integrityService,
    HossamFullAuth.Services.Pagination.ListPagination? pagination = null) : IBankAccountLedgerQueryService
{
    public async Task<BankAccountLedgerPageViewModel?> GetAsync(
        int bankAccountId,
        BankAccountTransactionType? type,
        BankAccountTransactionDirection? direction,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken cancellationToken = default)
    {
        var account = await context.BankAccounts.AsNoTracking()
            .Where(item => item.Id == bankAccountId)
            .Select(item => new { item.Id, item.AccountName, item.AccountValue })
            .SingleOrDefaultAsync(cancellationToken);
        if (account == null) return null;

        var query = context.BankAccountTransactions.AsNoTracking()
            .Where(item => item.BankAccountId == bankAccountId);
        if (type.HasValue) query = query.Where(item => item.TransactionType == type);
        if (direction.HasValue) query = query.Where(item => item.Direction == direction);
        if (fromDate.HasValue) query = query.Where(item => item.TransactionDate >= fromDate.Value.Date);
        if (toDate.HasValue) query = query.Where(item => item.TransactionDate < toDate.Value.Date.AddDays(1));

        if (pagination != null) query = await pagination.ApplyAsync(query.OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.Id), cancellationToken);
        var rows = await query
            .Include(item => item.Payment)
            .Include(item => item.Cheque)
            .Include(item => item.Expense)
            .Include(item => item.Salary)
            .Include(item => item.Installment)
            .Include(item => item.CreatedBy)
            .OrderByDescending(item => item.Id)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        var integrity = await integrityService.EvaluateAsync(bankAccountId, cancellationToken);
        if (integrity == null) return null;

        return new BankAccountLedgerPageViewModel(
            account.Id,
            account.AccountName,
            account.AccountValue,
            integrity,
            rows.Select(ToViewModel).ToList(),
            type,
            direction,
            fromDate,
            toDate);
    }

    private static BankAccountLedgerTransactionViewModel ToViewModel(BankAccountTransaction item) =>
        new(
            item.Id,
            item.TransactionDate,
            item.TransactionType,
            item.Direction,
            item.Amount,
            item.BalanceBefore,
            item.BalanceAfter,
            Source(item),
            item.Description,
            item.CreatedBy?.FullName ?? item.CreatedBy?.UserName ?? item.CreatedByUser,
            item.CreateDate);

    private static string Source(BankAccountTransaction item) => item.TransactionType switch
    {
        BankAccountTransactionType.OpeningBalance => "Bank Account opening",
        BankAccountTransactionType.CashPaymentReceipt or BankAccountTransactionType.TransferPaymentReceipt =>
            $"Payment #{item.PaymentId}",
        BankAccountTransactionType.ChequeClearance =>
            $"Payment #{item.PaymentId} / Cheque {item.Cheque?.ChequeNo ?? "#" + item.ChequeId}",
        BankAccountTransactionType.ReturnedChequeTransferSettlement =>
            $"Returned Cheque #{item.ChequeId} Transfer Settlement (#{item.ChequeSettlementId})",
        BankAccountTransactionType.ReturnedChequeCashSettlement =>
            $"Returned Cheque #{item.ChequeId} Cash Settlement (#{item.ChequeSettlementId})",
        BankAccountTransactionType.ReplacementChequeClearance =>
            $"Replacement Cheque {item.Cheque?.ChequeNo ?? "#" + item.ChequeId} Clearance (#{item.ChequeSettlementId})",
        BankAccountTransactionType.InstallmentTransactionReceipt =>
            $"Installment Collection Tx #{item.PaymentTransactionId}",
        BankAccountTransactionType.InternalTransferOut =>
            $"Internal Cash Sweep Out (Transfer #{item.AccountTransferId})",
        BankAccountTransactionType.InternalTransferIn =>
            $"Internal Cash Sweep In (Transfer #{item.AccountTransferId})",
        BankAccountTransactionType.InternalTransferReversalIn =>
            $"Internal Transfer Reversal In (Transfer #{item.AccountTransferId})",
        BankAccountTransactionType.InternalTransferReversalOut =>
            $"Internal Transfer Reversal Out (Transfer #{item.AccountTransferId})",
        BankAccountTransactionType.ReconciliationChequePosting =>
            $"Reconciliation execution #{item.FinancialReconciliationExecutionId}",
        BankAccountTransactionType.ExpensePayment or BankAccountTransactionType.ExpenseReversal =>
            $"Expense #{item.ExpenseId}",
        BankAccountTransactionType.SalaryPayment => $"Salary #{item.SalaryId}",
        _ => $"Installment #{item.InstallmentId}"
    };
}
