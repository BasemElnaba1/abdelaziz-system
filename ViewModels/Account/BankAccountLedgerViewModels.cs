using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Accounts;

namespace HossamFullAuth.ViewModels.Account;

public sealed record BankAccountLedgerTransactionViewModel(
    int Id,
    DateTime TransactionDate,
    BankAccountTransactionType TransactionType,
    BankAccountTransactionDirection Direction,
    decimal Amount,
    decimal BalanceBefore,
    decimal BalanceAfter,
    string SourceReference,
    string Description,
    string CreatedBy,
    DateTime CreatedDate);

public sealed record BankAccountLedgerPageViewModel(
    int BankAccountId,
    string AccountName,
    decimal CurrentBalance,
    BankAccountLedgerIntegrityResult Integrity,
    IReadOnlyList<BankAccountLedgerTransactionViewModel> Transactions,
    BankAccountTransactionType? TypeFilter,
    BankAccountTransactionDirection? DirectionFilter,
    DateTime? FromDate,
    DateTime? ToDate);

public sealed record BankAccountLedgerIntegrityPageViewModel(
    IReadOnlyList<BankAccountLedgerIntegrityResult> Accounts)
{
    public int Healthy => Accounts.Count(item => item.Status == BankAccountLedgerIntegrityStatus.Healthy);
    public int RequiresReview => Accounts.Count(item => item.Status == BankAccountLedgerIntegrityStatus.ReviewRequired);
    public int CriticalConflict => Accounts.Count(item => item.Status == BankAccountLedgerIntegrityStatus.CriticalConflict);
}
