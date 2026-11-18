using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Expenses;

namespace HossamFullAuth.ViewModels.Supplier;

public class SupplierFormViewModel
{
    [Required, StringLength(200)]
    [Display(Name = "Supplier Name")]
    public string Name { get; set; } = string.Empty;

    [StringLength(100)]
    [Display(Name = "Account Number")]
    public string? AccNO { get; set; }

    [Required, StringLength(50)]
    [Display(Name = "Phone")]
    public string PhoneNumber { get; set; } = string.Empty;

    [StringLength(50)]
    [Display(Name = "Secondary Phone")]
    public string? PhoneNumber2 { get; set; }

    [EmailAddress, StringLength(200)]
    public string? Email { get; set; }

    [StringLength(500)]
    public string? Address { get; set; }

    [StringLength(200)]
    [Display(Name = "Bank Name")]
    public string? BankName { get; set; }

    [MinLength(1, ErrorMessage = "Select at least one service type.")]
    [Display(Name = "Services")]
    public int[] SelectedServiceTypeIds { get; set; } = [];

    public IReadOnlyList<SupplierServiceOptionViewModel> ServiceOptions { get; set; } = [];
}

public sealed class SupplierIndexViewModel
{
    public string Search { get; init; } = string.Empty;
    public int? ServiceTypeId { get; init; }
    public IReadOnlyList<SupplierServiceOptionViewModel> ServiceOptions { get; init; } = [];
    public IReadOnlyList<SupplierIndexRowViewModel> Suppliers { get; init; } = [];
}

public sealed record SupplierServiceOptionViewModel(int Id, string Name);

public sealed record SupplierIndexRowViewModel(
    int Id,
    string Name,
    string PhoneNumber,
    string PhoneNumber2,
    string Email,
    IReadOnlyList<string> Services,
    int TotalContracts,
    decimal TotalExpenses,
    decimal TotalPaid,
    decimal Outstanding,
    bool IsActive);

public sealed class SupplierDetailsViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string AccNO { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string PhoneNumber2 { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string BankName { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public DateTime? FromDate { get; init; }
    public DateTime? ToDate { get; init; }
    public bool IsExpenseFilterApplied { get; init; }
    public IReadOnlyList<string> Services { get; init; } = [];
    public int TotalContracts { get; init; }
    public decimal TotalAgreementValue { get; init; }
    public decimal TotalExpenses { get; init; }
    public decimal TotalPaid { get; init; }
    public decimal OutstandingAmount { get; init; }
    public int PropertiesWorkedOn { get; init; }
    public int UnitsWorkedOn { get; init; }
    public IReadOnlyList<SupplierContractSummaryViewModel> Contracts { get; init; } = [];
    public IReadOnlyList<SupplierExpenseSummaryViewModel> Expenses { get; init; } = [];
    public IReadOnlyList<SupplierWorkedLocationViewModel> WorkedLocations { get; init; } = [];
    public IReadOnlyList<SupplierActivityViewModel> Activity { get; init; } = [];
}

public sealed record SupplierContractSummaryViewModel(
    int Id,
    int ProjectId,
    int? TypeOfServiceId,
    string ServiceName,
    int? UnitId,
    string UnitName,
    DateTime StartDate,
    DateTime EndDate,
    decimal Amount,
    int ExpenseCount,
    decimal TotalExpenses,
    decimal TotalPaid,
    decimal Outstanding,
    bool IsClosed,
    string ProjectName,
    bool IsArchived);

public sealed record SupplierExpenseSummaryViewModel(
    int Id,
    DateTime Date,
    string ProjectName,
    string UnitName,
    string ExpenseType,
    string Description,
    decimal Amount,
    bool IsDone,
    bool HasPaymentPosting,
    bool HasReversalPosting,
    int? RequestId,
    string RequestReference,
    int? SupplierContractId)
{
    public ExpenseReportingStatus Status => ExpenseReportingPresentation.Resolve(
        IsDone,
        HasPaymentPosting,
        HasReversalPosting);
    public bool IsPaid => Status == ExpenseReportingStatus.Paid;
    public bool IsPending => Status == ExpenseReportingStatus.Pending;
    public string StatusLabel => ExpenseReportingPresentation.Label(Status);
}

public sealed record SupplierWorkedLocationViewModel(
    int ProjectId,
    string ProjectName,
    int? UnitId,
    string UnitName,
    string Source);

public sealed record SupplierActivityViewModel(
    DateTime Date,
    string Title,
    string Description,
    string Status);

public sealed record SupplierOperationResult(bool Succeeded, string? Error = null, int? SupplierId = null)
{
    public static SupplierOperationResult Success(int? supplierId = null) => new(true, null, supplierId);
    public static SupplierOperationResult Failure(string error) => new(false, error);
}
