using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Expenses;

public enum ExpenseSourceFilter
{
    All,
    SupplierContract,
    Request
}

public enum ExpensePaymentStatusFilter
{
    All,
    Paid,
    Pending,
    PaymentReversed,
    RequiresReview
}

public enum ExpenseAttachmentType
{
    Receipt,
    Approval
}

public sealed class ExpenseIndexQuery : IValidatableObject
{
    public string Search { get; set; } = string.Empty;
    public int? ProjectId { get; set; }
    public int? UnitId { get; set; }
    public int? TenantId { get; set; }
    public int? SupplierId { get; set; }
    public int? ServiceId { get; set; }
    public ExpenseSourceFilter Source { get; set; }
    public ExpensePaymentStatusFilter Status { get; set; }

    [DataType(DataType.Date)]
    public DateTime? FromDate { get; set; }

    [DataType(DataType.Date)]
    public DateTime? ToDate { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 100;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Enum.IsDefined(Source))
            yield return new ValidationResult("The selected source filter is invalid.", [nameof(Source)]);
        if (!Enum.IsDefined(Status))
            yield return new ValidationResult("The selected payment-status filter is invalid.", [nameof(Status)]);
        if (FromDate.HasValue && ToDate.HasValue && FromDate.Value.Date > ToDate.Value.Date)
            yield return new ValidationResult(
                "From Date must be on or before To Date.",
                [nameof(FromDate), nameof(ToDate)]);
    }
}

public sealed record ExpenseOptionViewModel(int Id, string Name);

public sealed record ExpenseSummaryViewModel(
    decimal TotalExpenses,
    decimal TotalPaid,
    decimal Outstanding,
    int ExpenseCount);

public sealed record ExpenseListItemViewModel(
    int Id,
    string Reference,
    string SupplierName,
    string ServiceName,
    int ProjectId,
    string ProjectName,
    bool CanOpenProject,
    int? UnitId,
    string UnitName,
    bool CanOpenUnit,
    ExpenseSourceType SourceType,
    DateTime Date,
    decimal Amount,
    bool IsDone,
    bool SourceArchived,
    bool HasPaymentPosting,
    bool HasReversalPosting)
{
    public DateTime? DueDate { get; init; }
    public string? BankName { get; init; }
    public string? BankAccountNumber { get; init; }
    public string? ChequeNumber { get; init; }
    public ExpenseReportingStatus Status => ExpenseReportingPresentation.Resolve(
        IsDone,
        HasPaymentPosting,
        HasReversalPosting);
    public bool IsPaid => Status == ExpenseReportingStatus.Paid;
    public bool IsPending => Status == ExpenseReportingStatus.Pending;
    public bool HasPostingHistory => HasPaymentPosting || HasReversalPosting;
    public bool IsPaymentReversed => Status == ExpenseReportingStatus.PaymentReversed;
    public bool RequiresReview => Status == ExpenseReportingStatus.RequiresReview;
    public string StatusLabel => ExpenseReportingPresentation.Label(Status);
}

public sealed class ExpenseIndexViewModel
{
    public ExpenseIndexQuery Filters { get; init; } = new();
    public ExpenseSummaryViewModel Summary { get; init; } = new(0, 0, 0, 0);
    public IReadOnlyList<ExpenseListItemViewModel> Expenses { get; init; } = [];
    public IReadOnlyList<ExpenseOptionViewModel> Projects { get; init; } = [];
    public IReadOnlyList<ExpenseOptionViewModel> Units { get; init; } = [];
    public IReadOnlyList<ExpenseOptionViewModel> Suppliers { get; init; } = [];
    public IReadOnlyList<ExpenseOptionViewModel> Services { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalPages { get; init; }
    public bool HasFilters { get; init; }
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;
}

public sealed class ExpenseDetailsViewModel
{
    public DateTime? DueDate { get; init; }
    public string? BankName { get; init; }
    public string? BankAccountNumber { get; init; }
    public string? ChequeNumber { get; init; }
    public int Id { get; init; }
    public Guid Version { get; init; }
    public int? TenantId { get; init; }
    public string TenantName { get; init; } = "Not recorded";
    public bool CanOpenTenant { get; init; }
    public int? AssignedSupplierContractId { get; init; }
    public DateTime? PaymentDate { get; init; }
    public string? Notes { get; init; }
    public string ExpenseReference => $"EXP-{Id}";
    public string SourceReference { get; init; } = string.Empty;
    public ExpenseSourceType SourceType { get; init; }
    public int SourceId { get; init; }
    public bool SourceArchived { get; init; }
    public bool CanOpenSource { get; init; }
    public decimal Amount { get; init; }
    public DateTime Date { get; init; }
    public string Description { get; init; } = string.Empty;
    public bool IsDone { get; init; }
    public bool HasPaymentPosting { get; init; }
    public bool HasReversalPosting { get; init; }
    public ExpenseReportingStatus Status => ExpenseReportingPresentation.Resolve(
        IsDone,
        HasPaymentPosting,
        HasReversalPosting);
    public bool IsPaid => Status == ExpenseReportingStatus.Paid;
    public bool IsPending => Status == ExpenseReportingStatus.Pending;
    public bool HasPostingHistory => HasPaymentPosting || HasReversalPosting;
    public bool IsPaymentReversed => Status == ExpenseReportingStatus.PaymentReversed;
    public bool RequiresLegacyReversalReview => Status == ExpenseReportingStatus.RequiresReview;
    public string StatusLabel => ExpenseReportingPresentation.Label(Status);
    public string BankAccountName { get; init; } = string.Empty;
    public int SupplierId { get; init; }
    public string SupplierName { get; init; } = string.Empty;
    public string SupplierPhone { get; init; } = string.Empty;
    public string SupplierPhone2 { get; init; } = string.Empty;
    public string SupplierEmail { get; init; } = string.Empty;
    public bool CanOpenSupplier { get; init; }
    public string ServiceName { get; init; } = string.Empty;
    public int ProjectId { get; init; }
    public string ProjectName { get; init; } = string.Empty;
    public bool CanOpenProject { get; init; }
    public int? UnitId { get; init; }
    public string UnitName { get; init; } = string.Empty;
    public bool CanOpenUnit { get; init; }
    public DateTime? ContractStartDate { get; init; }
    public DateTime? ContractEndDate { get; init; }
    public decimal? AgreementValue { get; init; }
    public string RequestDescription { get; init; } = string.Empty;
    public DateTime? RequestDate { get; init; }
    public bool HasReceipt { get; init; }
    public bool HasApproval { get; init; }
    public string Scope => UnitId.HasValue ? $"Unit {UnitName}" : "Whole Property";
}

public sealed record ExpenseAttachmentLookup(
    string StorageKey,
    string ExpenseReference,
    ExpenseAttachmentType Type);
