using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Report;

public sealed class MainReportFilterViewModel : IValidatableObject
{
    public string? Search { get; set; }
    public HossamFullAuth.Models.Enums.TypeOfUnit? UnitType { get; set; }
    public HossamFullAuth.Models.Enums.UnitState? UnitStatus { get; set; }

    [Display(Name = "Building / Property")]
    [Required(ErrorMessage = "Select a property.")]
    public int? ProjectId { get; set; }

    [Display(Name = "From Date")]
    [Required(ErrorMessage = "Enter a from date.")]
    [DataType(DataType.Date)]
    public DateTime? FromDate { get; set; }

    [Display(Name = "To Date")]
    [Required(ErrorMessage = "Enter a to date.")]
    [DataType(DataType.Date)]
    public DateTime? ToDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FromDate.HasValue && ToDate.HasValue && FromDate.Value.Date > ToDate.Value.Date)
        {
            yield return new ValidationResult(
                "From Date must be on or before To Date.",
                [nameof(FromDate), nameof(ToDate)]);
        }
    }
}

public sealed record MainReportProjectOptionViewModel(int Id, string Name);
public sealed record MainReportPaymentQueryRow(
    int PaymentId,
    int UnitId,
    decimal Amount,
    DateTime DueDate,
    DateTime? ObligationPeriodStart,
    DateTime? ObligationPeriodEnd);

public sealed record FinancialReportPaymentResult(
    int PaymentId,
    decimal Amount,
    DateTime DueDate,
    Models.Enums.FinancialCollectionStatus Status,
    DateTime? CollectionDate,
    bool HasWarning);

public sealed class MainReportRowViewModel
{
    public int UnitId { get; init; }
    public string UnitNumber { get; init; } = string.Empty;
    public DateTime? ContractStartDate { get; init; }
    public DateTime? ContractEndDate { get; init; }
    public decimal ContractValue { get; init; }
    public decimal? PreviousYearCollected { get; init; }
    public decimal? CurrentYearCollected { get; init; }
    public decimal? DeferredToNextYear { get; init; }
    public decimal UnclassifiedCollected { get; init; }
    public decimal CollectedAmount { get; init; }
    public decimal CollectedDateUnknownAmount { get; init; }
    public decimal PendingAmount { get; init; }
    public decimal AwaitingChequeClearanceAmount { get; init; }
    public decimal ReturnedAmount { get; init; }
    public decimal RequiresReviewAmount { get; init; }
    public int RequiresReviewCount { get; init; }
    public decimal TotalApplicableObligations { get; init; }
    public decimal UnitExpenses { get; init; }
    public decimal NetIncome { get; init; }
    public int VacantDays { get; init; }
    public string CurrentStatus { get; init; } = string.Empty;
}

public sealed class MainReportTotalsViewModel
{
    public decimal ContractValue { get; init; }
    public decimal? PreviousYearCollected { get; init; }
    public decimal? CurrentYearCollected { get; init; }
    public decimal? DeferredToNextYear { get; init; }
    public decimal UnclassifiedCollected { get; init; }
    public decimal CollectedAmount { get; init; }
    public decimal CollectedDateUnknownAmount { get; init; }
    public decimal PendingAmount { get; init; }
    public decimal AwaitingChequeClearanceAmount { get; init; }
    public decimal ReturnedAmount { get; init; }
    public decimal RequiresReviewAmount { get; init; }
    public int RequiresReviewCount { get; init; }
    public decimal TotalApplicableObligations { get; init; }
    public decimal UnitExpenses { get; init; }
    public decimal NetIncome { get; init; }
    public int VacantDays { get; init; }
    public decimal AverageVacantDays { get; init; }
}

public sealed class MainReportViewModel
{
    public MainReportFilterViewModel Filters { get; init; } = new();
    public IReadOnlyList<MainReportProjectOptionViewModel> Properties { get; init; } = [];
    public string PropertyName { get; init; } = string.Empty;
    public IReadOnlyList<MainReportRowViewModel> Rows { get; init; } = [];
    public MainReportTotalsViewModel Totals { get; init; } = new();
    public bool HasReport { get; init; }
    public bool PaymentClassificationAvailable { get; init; }
    public string PaymentClassificationMessage { get; init; } = string.Empty;
}

public sealed record MainReportExportFile(byte[] Content, string ContentType, string FileName);
