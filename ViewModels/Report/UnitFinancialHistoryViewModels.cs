using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.ViewModels.Report;

public sealed class UnitFinancialHistoryFilterViewModel : IValidatableObject
{
    public int UnitId { get; set; }

    [Display(Name = "From Date")]
    [DataType(DataType.Date)]
    public DateTime? FromDate { get; set; }

    [Display(Name = "To Date")]
    [DataType(DataType.Date)]
    public DateTime? ToDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (UnitId <= 0)
        {
            yield return new ValidationResult("A valid unit is required.", [nameof(UnitId)]);
        }

        if (FromDate.HasValue != ToDate.HasValue)
        {
            yield return new ValidationResult(
                "Enter both dates, or leave both empty for All Time.",
                [nameof(FromDate), nameof(ToDate)]);
        }

        if (FromDate.HasValue && ToDate.HasValue && FromDate.Value.Date > ToDate.Value.Date)
        {
            yield return new ValidationResult(
                "From Date must be on or before To Date.",
                [nameof(FromDate), nameof(ToDate)]);
        }
    }
}

public sealed record UnitFinancialHeaderQueryRow(
    int UnitId,
    string UnitNumber,
    int PropertyId,
    string PropertyName,
    TypeOfUnit UnitType,
    UnitState CurrentStatus,
    DateTime RecordedDate);

public sealed record UnitFinancialContractQueryRow(
    int ContractId,
    string TenantName,
    DateTime StartDate,
    DateTime EndDate,
    decimal ContractValue,
    ContractState Status,
    bool IsPrimaryUnit);

public sealed record UnitFinancialPaymentQueryRow(
    int PaymentId,
    int ContractId,
    DateTime PaymentDate,
    decimal Amount,
    TypeOfPayment PaymentMethod,
    string TenantName,
    DateTime ContractStartDate,
    DateTime ContractEndDate,
    decimal ContractValue,
    DateTime? ObligationPeriodStart,
    DateTime? ObligationPeriodEnd);

public sealed record UnitFinancialExpenseQueryRow(
    int ExpenseId,
    DateTime Date,
    string ExpenseType,
    string Description,
    decimal Amount,
    int? RequestId,
    string RequestReference,
    int SupplierId,
    string SupplierName,
    int? SupplierContractId,
    bool IsDone,
    bool HasPaymentPosting,
    bool HasReversalPosting);

public sealed record UnitStatusHistoryQueryRow(DateTime Date, UnitState State);

public sealed class UnitFinancialHeaderViewModel
{
    public int UnitId { get; init; }
    public int PropertyId { get; init; }
    public string PropertyName { get; init; } = string.Empty;
    public string UnitNumber { get; init; } = string.Empty;
    public string UnitType { get; init; } = string.Empty;
    public string CurrentStatus { get; init; } = string.Empty;
    public string? CurrentTenant { get; init; }
    public int? CurrentContractId { get; init; }
    public DateTime? CurrentContractStart { get; init; }
    public DateTime? CurrentContractEnd { get; init; }
}

public sealed class UnitFinancialSummaryViewModel
{
    public decimal ContractValue { get; init; }
    public decimal CollectedIncome { get; init; }
    public decimal PendingAmount { get; init; }
    public decimal AwaitingChequeClearanceAmount { get; init; }
    public decimal ReturnedAmount { get; init; }
    public decimal RequiresReviewAmount { get; init; }
    public decimal CollectedDateUnknownAmount { get; init; }
    public decimal Expenses { get; init; }
    public decimal PendingExpenses { get; init; }
    public decimal NetIncome { get; init; }
    public int OccupiedDays { get; init; }
    public int VacantDays { get; init; }
    public decimal OccupancyPercentage { get; init; }
    public int ContractCount { get; init; }
}

public sealed record UnitStatusTimelineItemViewModel(
    DateTime Date,
    string Event,
    string Details,
    string Status);

public sealed class UnitContractHistoryViewModel
{
    public int ContractId { get; init; }
    public string Tenant { get; init; } = string.Empty;
    public DateTime StartDate { get; init; }
    public DateTime EndDate { get; init; }
    public DateTime EffectiveEndDate { get; init; }
    public decimal ContractValue { get; init; }
    public string Status { get; init; } = string.Empty;
    public decimal CollectedAmount { get; init; }
    public decimal OutstandingAmount { get; init; }
    public decimal AwaitingChequeClearanceAmount { get; init; }
    public decimal ReturnedAmount { get; init; }
    public decimal RequiresReviewAmount { get; init; }
    public decimal CollectedDateUnknownAmount { get; init; }
    public bool IsPrimaryUnit { get; init; }
}

public sealed class UnitPaymentHistoryViewModel
{
    public int PaymentId { get; init; }
    public int ContractId { get; init; }
    public DateTime PaymentDate { get; init; }
    public DateTime? CollectionDate { get; init; }
    public FinancialCollectionStatus FinancialStatus { get; init; }
    public string State { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string PaymentType { get; init; } = string.Empty;
    public string Tenant { get; init; } = string.Empty;
    public DateTime ContractStartDate { get; init; }
    public DateTime ContractEndDate { get; init; }
    public decimal ContractValue { get; init; }
    public string PeriodClassification { get; init; } = string.Empty;
    public bool IsPrimaryUnit { get; init; }
}

public sealed class UnitExpenseHistoryViewModel
{
    public int ExpenseId { get; init; }
    public DateTime Date { get; init; }
    public string ExpenseType { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public int? RequestId { get; init; }
    public string RequestReference { get; init; } = string.Empty;
    public int SupplierId { get; init; }
    public string Supplier { get; init; } = string.Empty;
    public int? SupplierContractId { get; init; }
    public string Status { get; init; } = string.Empty;
    public string SourceType => SupplierContractId.HasValue ? "Supplier Contract" : "Request";
    public string SourceReference => SupplierContractId.HasValue
        ? $"SC-{SupplierContractId.Value}"
        : string.IsNullOrWhiteSpace(RequestReference)
            ? RequestId?.ToString() ?? "—"
            : RequestReference;
}

public sealed class UnitPaymentTotalsViewModel
{
    public decimal TotalScheduled { get; init; }
    public decimal TotalCollected { get; init; }
    public decimal TotalPending { get; init; }
    public decimal TotalAwaitingChequeClearance { get; init; }
    public decimal TotalReturned { get; init; }
    public decimal TotalRequiresReview { get; init; }
    public decimal TotalCollectedDateUnknown { get; init; }
}

public sealed class UnitFinancialHistoryViewModel
{
    public UnitFinancialHistoryFilterViewModel Filters { get; init; } = new();
    public UnitFinancialHeaderViewModel Header { get; init; } = new();
    public UnitFinancialSummaryViewModel Summary { get; init; } = new();
    public IReadOnlyList<UnitStatusTimelineItemViewModel> Timeline { get; init; } = [];
    public IReadOnlyList<UnitContractHistoryViewModel> Contracts { get; init; } = [];
    public IReadOnlyList<UnitPaymentHistoryViewModel> Payments { get; init; } = [];
    public IReadOnlyList<UnitExpenseHistoryViewModel> Expenses { get; init; } = [];
    public UnitPaymentTotalsViewModel PaymentTotals { get; init; } = new();
    public decimal TotalUnitExpenses { get; init; }
    public bool IsAllTime { get; init; }
    public DateTime PeriodStart { get; init; }
    public DateTime PeriodEnd { get; init; }
    public bool HasLinkedContractFinancials { get; init; }
    public string FinancialAttributionMessage { get; init; } = string.Empty;
}
