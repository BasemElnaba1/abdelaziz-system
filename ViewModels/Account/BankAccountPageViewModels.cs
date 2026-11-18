namespace HossamFullAuth.ViewModels.Account;

using HossamFullAuth.Services.Accounts;

public sealed record BankAccountIndexViewModel(IReadOnlyList<ViewAccountViewModel> Accounts);

public sealed record BankAccountStaffIndexViewModel(IReadOnlyList<ViewAccountViewModel> Accounts);

public sealed record BankAccountSelectionOptionViewModel(
    int Id,
    string AccountName,
    decimal CurrentBalance)
{
    public string DisplayName => AccountName;
}

public enum BankAccountActivityKind
{
    Expense,
    InvestmentInstallment,
    Salary
}

public sealed record BankAccountActivityViewModel(
    int Id,
    BankAccountActivityKind Kind,
    DateTime Date,
    string Reference,
    string Description,
    decimal Amount,
    bool IsPosted,
    string Status,
    string? Controller = null,
    string? Action = null);

public sealed record BankAccountRelatedItemViewModel(
    int Id,
    string Name,
    string Reference,
    string? Controller = null,
    string? Action = null);

public sealed record BankAccountDetailsViewModel(
    ViewAccountViewModel Account,
    IReadOnlyList<BankAccountActivityViewModel> Activity,
    IReadOnlyList<BankAccountRelatedItemViewModel> Properties,
    IReadOnlyList<BankAccountRelatedItemViewModel> Investments,
    BankAccountLedgerIntegrityResult? LedgerIntegrity = null)
{
    public int PostedActivityCount => Activity.Count(item => item.IsPosted);
    public decimal PostedOutgoingTotal => Activity
        .Where(item => item.IsPosted)
        .Sum(item => item.Amount);
}

public enum BankAccountEditStatus
{
    Succeeded,
    NotFound,
    ValidationFailed,
    ConcurrencyConflict
}

public sealed record BankAccountEditResult(
    BankAccountEditStatus Status,
    string? Error = null)
{
    public bool Succeeded => Status == BankAccountEditStatus.Succeeded;
}
