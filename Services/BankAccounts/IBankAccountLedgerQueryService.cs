using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Account;

namespace HossamFullAuth.Services.Accounts;

public interface IBankAccountLedgerQueryService
{
    Task<BankAccountLedgerPageViewModel?> GetAsync(
        int bankAccountId,
        BankAccountTransactionType? type,
        BankAccountTransactionDirection? direction,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken cancellationToken = default);
}
