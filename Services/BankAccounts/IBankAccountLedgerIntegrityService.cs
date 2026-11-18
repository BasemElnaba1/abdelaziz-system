using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Services.Accounts;

public interface IBankAccountLedgerIntegrityService
{
    Task<BankAccountLedgerIntegrityResult?> EvaluateAsync(
        int bankAccountId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BankAccountLedgerIntegrityResult>> EvaluateAllAsync(
        CancellationToken cancellationToken = default);
}

public sealed record BankAccountLedgerIntegrityIssue(string Code, string Message);

public sealed record BankAccountLedgerIntegrityResult(
    int BankAccountId,
    string AccountName,
    BankAccountLedgerIntegrityStatus Status,
    decimal CurrentBalance,
    decimal? ReconstructedBalance,
    int BaselineCount,
    int TransactionCount,
    IReadOnlyList<BankAccountLedgerIntegrityIssue> Issues)
{
    public bool IsHealthy => Status == BankAccountLedgerIntegrityStatus.Healthy;
}
