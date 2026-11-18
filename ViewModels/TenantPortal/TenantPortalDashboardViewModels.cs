namespace HossamFullAuth.ViewModels.TenantPortal;

public sealed record TenantPortalDashboardViewModel(
    string TenantName,
    IReadOnlyList<TenantPortalContractOptionViewModel> Contracts,
    TenantPortalContractSummaryViewModel? Contract,
    TenantPortalPaymentSummaryViewModel PaymentSummary,
    IReadOnlyList<TenantPortalPaymentItemViewModel> UpcomingPayments,
    IReadOnlyList<TenantPortalPaymentItemViewModel> AllPayments,
    IReadOnlyList<TenantPortalChequeItemViewModel> Cheques,
    IReadOnlyList<TenantPortalActivityViewModel> RecentActivity,
    TenantPortalDepositViewModel? Deposit,
    IReadOnlyList<TenantPortalAlertViewModel> Alerts)
{
    public bool HasContracts => Contract != null;
}

public sealed record TenantPortalContractOptionViewModel(
    int ContractId,
    string ContractNumber,
    string PropertyName,
    string UnitName,
    string Status,
    bool IsSelected);

public sealed record TenantPortalContractSummaryViewModel(
    int ContractId,
    string ContractNumber,
    string PropertyName,
    string UnitName,
    DateTime StartDate,
    DateTime EndDate,
    decimal ContractAmount,
    decimal? ScheduledInstallmentAmount,
    int NumberOfPayments,
    string PaymentMethod,
    string Status,
    string StatusClasses,
    string RemainingTerm,
    DateTime? TerminationDate);

public sealed record TenantPortalPaymentSummaryViewModel(
    decimal ContractAmount,
    decimal CollectedAmount,
    decimal RemainingAmount,
    decimal OverdueAmount,
    DateTime? NextPaymentDue,
    decimal? NextPaymentAmount)
{
    public static TenantPortalPaymentSummaryViewModel Empty { get; } = new(0, 0, 0, 0, null, null);
}

public sealed record TenantPortalPaymentItemViewModel(
    int PaymentId,
    DateTime DueDate,
    decimal Amount,
    string PaymentMethod,
    string PaymentType,
    string Status,
    string StatusClasses,
    string DueLabel,
    int DaysUntilDue)
{
    public HossamFullAuth.Models.Enums.FinancialCollectionStatus CollectionStatus { get; init; }
    public string? ChequeNumber { get; init; }
    public string? ReturnReason { get; init; }
}

public sealed record TenantPortalChequeItemViewModel(
    int ChequeId,
    string ChequeNumber,
    string BankName,
    decimal Amount,
    DateTime DueDate,
    string Status,
    string StatusClasses,
    DateTime? ReturnedDate,
    string? ReturnReason);

public sealed record TenantPortalActivityViewModel(
    DateTime Date,
    string Description,
    decimal Amount,
    string Status,
    string StatusClasses);

public sealed record TenantPortalDepositViewModel(
    decimal Amount,
    string PaymentMethod,
    string Status,
    string StatusClasses);

public sealed record TenantPortalAlertViewModel(
    string Title,
    string Message,
    string Classes);
