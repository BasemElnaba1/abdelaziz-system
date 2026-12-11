using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.ViewModels.Contract;

public sealed class EscalateToLegalInput
{
    public int ContractId { get; set; }

    [StringLength(120)]
    public string? CaseNumber { get; set; }

    [DataType(DataType.Date)]
    public DateTime OpenedDate { get; set; } = DateTime.Today;

    [StringLength(2000)]
    public string? Notes { get; set; }

    /// <summary>
    /// Checked by default in the UI: tenant still occupies the unit pending eviction.
    /// ReleaseUnit is the inverse (!UnitStillOccupied).
    /// </summary>
    public bool UnitStillOccupied { get; set; } = true;
}

public sealed record EscalateToLegalPreviewItemViewModel(
    int PaymentId,
    DateTime DueDate,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal AmountToFreeze,
    TypeOfPayment Method,
    string? ChequeNo,
    ChequeStatus? ChequeStatus);

public sealed record EscalateToLegalPreviewViewModel(
    int ContractId,
    string ContractReference,
    string TenantName,
    string UnitSummary,
    int UnpaidInstallmentCount,
    int PartiallyPaidInstallmentCount,
    decimal TotalAmountToFreeze,
    int ChequesToHoldCount,
    IReadOnlyList<EscalateToLegalPreviewItemViewModel> Items);

public sealed class SettleLegalCaseInput
{
    public int LegalCaseId { get; set; }
    public List<int> SelectedPaymentIds { get; set; } = new();
    public decimal? LumpSumAmount { get; set; }

    [DataType(DataType.Date)]
    public DateTime PaymentDate { get; set; } = DateTime.Today;

    public TypeOfPayment PaymentMethod { get; set; } = TypeOfPayment.BankTransfer;
    public int TargetAccountId { get; set; }

    [StringLength(200)]
    public string? ReferenceNumber { get; set; }

    [StringLength(2000)]
    public string? JudgmentSummary { get; set; }

    public bool CloseRemainderAsBadDebt { get; set; }
}

public sealed class MarkLegalCaseBadDebtInput
{
    public int LegalCaseId { get; set; }

    [DataType(DataType.Date)]
    public DateTime JudgmentDate { get; set; } = DateTime.Today;

    [StringLength(2000)]
    public string? JudgmentSummary { get; set; }
}

public sealed class EarlyTerminationInput
{
    public int ContractId { get; set; }

    [Required]
    [DataType(DataType.Date)]
    public DateTime ActualTerminationDate { get; set; } = DateTime.Today;

    [StringLength(1000)]
    public string? Reason { get; set; }
}

public sealed record EarlyTerminationPreviewItemViewModel(
    int PaymentId,
    DateTime DueDate,
    decimal Amount,
    State State,
    TypeOfPayment Method,
    string? ChequeNo,
    ChequeStatus? ChequeStatus,
    bool IsPaid,
    bool IsUnpaidArrears);

public sealed record EarlyTerminationPreviewViewModel(
    int ContractId,
    DateTime ActualTerminationDate,
    string UnitCodesSummary,
    bool UnitReleaseImmediate,
    DateTime UnitAvailableDate,
    int PreservedCount,
    int PreservedPaidCount,
    int PreservedUnpaidArrearsCount,
    decimal PreservedUnpaidArrearsAmount,
    int VoidedInstallmentCount,
    decimal VoidedInstallmentAmount,
    int CancelledChequesCount,
    IReadOnlyList<EarlyTerminationPreviewItemViewModel> PreservedItems,
    IReadOnlyList<EarlyTerminationPreviewItemViewModel> VoidedItems);

public sealed record ContractLifecycleResult(
    bool Succeeded,
    string Message,
    int? ContractId = null,
    int? LegalCaseId = null,
    IReadOnlyList<string>? Errors = null)
{
    public static ContractLifecycleResult Success(string message, int? contractId = null, int? legalCaseId = null) =>
        new(true, message, contractId, legalCaseId, []);

    public static ContractLifecycleResult Failure(string error) =>
        new(false, error, null, null, [error]);
}

public sealed record LegalCaseListItemViewModel(
    int Id,
    int ContractId,
    string ContractReference,
    string CaseNumber,
    string TenantName,
    string PropertyName,
    string UnitSummary,
    DateTime OpenedDate,
    decimal FrozenTotalSnapshot,
    decimal CurrentFrozenRemaining,
    decimal RecoveredAmount,
    decimal BadDebtAmount,
    LegalCaseStatus Status,
    DateTime? JudgmentDate,
    bool UnitReleasedAtEscalation);

public sealed record LegalCasesReportViewModel(
    decimal InDisputeOpenTotal,
    int OpenCasesCount,
    decimal RecoveredPaidTotal,
    decimal UncollectibleBadDebtTotal,
    int TotalCasesCount,
    string StatusFilter,
    string? Search,
    int? OpenCaseId,
    IReadOnlyList<LegalCaseListItemViewModel> Cases);

public sealed record LegalCaseDrawerInstallmentViewModel(
    int PaymentId,
    DateTime DueDate,
    decimal Amount,
    State State,
    TypeOfPayment Method,
    string? ChequeNo,
    ChequeStatus? ChequeStatus,
    string? Notes,
    string? TargetAccountName);

public sealed record LegalCaseAccountOptionViewModel(
    int Id,
    string AccountName,
    PropertyAccountType AccountType,
    decimal Balance,
    bool IsDefaultForProperty,
    string? BankName);

public sealed record LegalCaseDetailDrawerViewModel(
    int Id,
    int ContractId,
    string ContractReference,
    string CaseNumber,
    DateTime OpenedDate,
    LegalCaseStatus Status,
    string TenantName,
    string PropertyName,
    string UnitSummary,
    decimal FrozenTotalSnapshot,
    decimal CurrentFrozenRemaining,
    decimal RecoveredAmount,
    decimal BadDebtAmount,
    DateTime? JudgmentDate,
    string JudgmentSummary,
    string Notes,
    DateTime? ClosedAt,
    bool UnitReleasedAtEscalation,
    int? DefaultCashAccountId,
    int? DefaultBankAccountId,
    IReadOnlyList<LegalCaseDrawerInstallmentViewModel> Installments,
    IReadOnlyList<LegalCaseAccountOptionViewModel> Accounts);
