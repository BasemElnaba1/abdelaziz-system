using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Expenses;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.ViewModels.SupplierContractViewModel;

public class SupplierContractFormViewModel : IValidatableObject
{
    [EnumDataType(typeof(HossamFullAuth.Models.Enums.CoverageType))]
    public HossamFullAuth.Models.Enums.CoverageType CoverageType { get; set; } = HossamFullAuth.Models.Enums.CoverageType.OwnerExtraCharge;
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a supplier.")]
    public int SupplierId { get; set; }

    [Display(Name = "Services")]
    public List<int> TypeOfServiceIds { get; set; } = [];

    // Compatibility for existing single-service callers.
    [Display(Name = "Service")]
    public int? TypeOfServiceId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a property.")]
    [Display(Name = "Property")]
    public int ProjectId { get; set; }

    [Display(Name = "Unit")]
    public int? UnitId { get; set; }

    [Display(Name = "Unit-specific contract")]
    public bool IsUnitSpecific { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Start Date")]
    public DateTime StartDate { get; set; } = DateTime.Today;

    [DataType(DataType.Date)]
    [Display(Name = "End Date")]
    public DateTime EndDate { get; set; } = DateTime.Today.AddYears(1);

    [Range(typeof(decimal), "0.01", "999999999999.99")]
    [Display(Name = "Contract Amount")]
    public decimal Amount { get; set; }

    [Range(1, 120)]
    [Display(Name = "Number of Payments")]
    public int NumberOfPayments { get; set; } = 1;

    [Display(Name = "Contract Attachment")]
    public IFormFile? Attachment { get; set; }

    public string ExistingAttachmentKey { get; set; } = string.Empty;
    public bool IsClosed { get; set; }
    public bool HasLegacyUnspecifiedService { get; set; }
    public bool SupplierIsPreselected { get; set; }
    public IReadOnlyList<SupplierContractOptionViewModel> SupplierOptions { get; set; } = [];
    public IReadOnlyList<SupplierContractOptionViewModel> ServiceOptions { get; set; } = [];
    public IReadOnlyList<SupplierContractOptionViewModel> ProjectOptions { get; set; } = [];
    public IReadOnlyList<SupplierContractOptionViewModel> UnitOptions { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndDate.Date < StartDate.Date)
            yield return new ValidationResult("End Date must be on or after Start Date.", [nameof(EndDate)]);

        if (IsUnitSpecific && !UnitId.HasValue)
            yield return new ValidationResult("Select a unit for a unit-specific contract.", [nameof(UnitId)]);

        if (!IsUnitSpecific && UnitId.HasValue)
            yield return new ValidationResult("Whole-property contracts cannot have a unit.", [nameof(UnitId)]);
    }
}

public sealed class CreateSupplierContractPageViewModel : SupplierContractFormViewModel
{
    public List<SupplierContractPaymentInput> Payments { get; set; } = [];
}

public sealed class SupplierContractPaymentInput
{
    [Range(typeof(decimal), "0.01", "999999999999.99")]
    public decimal Amount { get; set; }
    [DataType(DataType.Date)] public DateTime DueDate { get; set; }
    [StringLength(200)] public string? BankName { get; set; }
    [StringLength(100)] public string? BankAccountNumber { get; set; }
    [StringLength(100)] public string? ChequeNumber { get; set; }
}

public sealed class EditSupplierContractPageViewModel : SupplierContractFormViewModel;

public sealed record SupplierContractOptionViewModel(int Id, string Name);

public sealed class SupplierContractIndexViewModel
{
    public int? SupplierId { get; init; }
    public IReadOnlyList<SupplierContractOptionViewModel> SupplierOptions { get; init; } = [];
    public IReadOnlyList<SupplierContractIndexRowViewModel> Contracts { get; init; } = [];
}

public sealed record SupplierContractIndexRowViewModel(
    int Id,
    string SupplierName,
    string ServiceName,
    string ProjectName,
    string UnitName,
    DateTime StartDate,
    DateTime EndDate,
    decimal ContractAmount,
    decimal IncurredExpenses,
    decimal Paid,
    decimal Outstanding,
    bool IsClosed,
    bool IsArchived)
{
    public string Reference => $"SC-{Id}";
    public string Scope => string.IsNullOrWhiteSpace(UnitName) ? "Whole Property" : $"Unit {UnitName}";
}

public sealed class SupplierContractDetailsViewModel
{
    public int Id { get; init; }
    public string Reference => $"SC-{Id}";
    public int SupplierId { get; init; }
    public string SupplierName { get; init; } = string.Empty;
    public string ServiceName { get; init; } = string.Empty;
    public int ProjectId { get; init; }
    public string ProjectName { get; init; } = string.Empty;
    public int? UnitId { get; init; }
    public string UnitName { get; init; } = string.Empty;
    public string Scope => UnitId.HasValue ? $"Unit {UnitName}" : "Whole Property";
    public DateTime StartDate { get; init; }
    public DateTime EndDate { get; init; }
    public decimal ContractAmount { get; init; }
    public int NumberOfPayments { get; init; }
    public bool IsClosed { get; init; }
    public bool IsArchived { get; init; }
    public string AttachmentKey { get; init; } = string.Empty;
    public decimal TotalExpenses { get; init; }
    public decimal TotalPaid { get; init; }
    public decimal Outstanding { get; init; }
    public IReadOnlyList<SupplierContractExpenseRowViewModel> Expenses { get; init; } = [];
    public int ExpenseCount => Expenses.Count;
    public int PaidExpenseCount => Expenses.Count(expense => expense.Status == ExpenseReportingStatus.Paid);
    public int PendingExpenseCount => Expenses.Count(expense => expense.Status == ExpenseReportingStatus.Pending);
    public int ReversedExpenseCount => Expenses.Count(expense => expense.Status == ExpenseReportingStatus.PaymentReversed);
    public int RequiresReviewExpenseCount => Expenses.Count(expense => expense.Status == ExpenseReportingStatus.RequiresReview);
    public decimal PaidProgressPercentage => TotalExpenses <= 0
        ? 0
        : Math.Round(TotalPaid / TotalExpenses * 100m, 1);
}

public sealed record SupplierContractExpenseRowViewModel(
    int Id,
    DateTime Date,
    string Description,
    decimal Amount,
    bool IsDone,
    string BankAccountName,
    bool HasReceipt,
    bool HasApproval,
    bool HasPaymentPosting,
    bool HasReversalPosting)
{
    public ExpenseReportingStatus Status => ExpenseReportingPresentation.Resolve(
        IsDone,
        HasPaymentPosting,
        HasReversalPosting);
    public bool IsPaid => Status == ExpenseReportingStatus.Paid;
    public bool IsPending => Status == ExpenseReportingStatus.Pending;
    public bool HasPostingHistory => HasPaymentPosting || HasReversalPosting;
    public bool IsPaymentReversed => Status == ExpenseReportingStatus.PaymentReversed;
    public string StatusLabel => ExpenseReportingPresentation.Label(Status);
}

public sealed record SupplierContractOperationResult(bool Succeeded, string? Error = null, int? ContractId = null)
{
    public static SupplierContractOperationResult Success(int contractId) => new(true, null, contractId);
    public static SupplierContractOperationResult Failure(string error) => new(false, error);
}
