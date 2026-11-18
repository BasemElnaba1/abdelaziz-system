using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Entities;

namespace HossamFullAuth.ViewModels.Expenses;

// Relationships are deliberately absent from the posted form. The route selects the request.
public sealed class RecordRequestExpenseViewModel
{
    public Guid Version { get; set; }
    [Range(typeof(decimal), "0", "999999999.99")]
    public decimal Amount { get; set; }
    [DataType(DataType.Date)]
    public DateTime Date { get; set; } = DateTime.Today;
    [Required, StringLength(2000)]
    public string Description { get; set; } = string.Empty;
    [StringLength(2000)]
    public string? Notes { get; set; }
    public IFormFile? ReceiptAttachment { get; set; }
}

public sealed record RequestExpenseHistoryItem(int Id, decimal Amount, DateTime Date,
    bool IsDone, bool HasPaymentPosting, bool HasReversalPosting, DateTime? PaymentDate)
{
    public ExpenseReportingStatus Status => ExpenseReportingPresentation.Resolve(IsDone, HasPaymentPosting, HasReversalPosting);
    public string StatusLabel => ExpenseReportingPresentation.Label(Status);
    public bool IsPaid => Status == ExpenseReportingStatus.Paid;
}

public sealed class RequestExpensePageViewModel
{
    public int RequestId { get; init; }
    public string Reference { get; init; } = "";
    public string PropertyName { get; init; } = "";
    public string UnitName { get; init; } = "";
    public string TenantName { get; init; } = "Not recorded";
    public string SupplierName { get; init; } = "";
    public string ServiceName { get; init; } = "";
    public int? SupplierContractId { get; init; }
    public SupplierJobEntry? Submission { get; init; }
    public bool CanRecord { get; init; }
    public string? UnavailableReason { get; init; }
    public IReadOnlyList<RequestExpenseHistoryItem> Expenses { get; init; } = [];
    public decimal Total => Expenses.Sum(e => e.Amount);
    public decimal Paid => Expenses.Where(e => e.IsPaid).Sum(e => e.Amount);
    public RecordRequestExpenseViewModel Form { get; set; } = new();
}
