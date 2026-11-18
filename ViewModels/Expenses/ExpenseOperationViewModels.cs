using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.ViewModels.Expenses;

public enum ExpenseSourceType
{
    Request,
    SupplierContract
}

public enum ExpenseOperationStatus
{
    Succeeded,
    ValidationFailed,
    NotFound,
    AlreadyPaid,
    AlreadyPending,
    ConcurrencyConflict
}

public sealed record ExpenseOperationResult(
    ExpenseOperationStatus Status,
    string? Error = null,
    int? ExpenseId = null,
    ExpenseSourceType? SourceType = null,
    int? SourceId = null)
{
    public bool Succeeded => Status == ExpenseOperationStatus.Succeeded;

    public static ExpenseOperationResult Success(
        int expenseId,
        ExpenseSourceType sourceType,
        int sourceId) => new(
        ExpenseOperationStatus.Succeeded,
        ExpenseId: expenseId,
        SourceType: sourceType,
        SourceId: sourceId);

    public static ExpenseOperationResult Failure(
        ExpenseOperationStatus status,
        string error,
        int? expenseId = null) => new(status, error, expenseId);
}

public sealed class EditExpenseOperationViewModel
{
    [DataType(DataType.Date)] public DateTime? DueDate { get; set; }
    [StringLength(200)] public string? BankName { get; set; }
    [StringLength(100)] public string? BankAccountNumber { get; set; }
    [StringLength(100)] public string? ChequeNumber { get; set; }
    public int Id { get; set; }
    public Guid Version { get; set; }

    [Range(typeof(decimal), "0", "79228162514264337593543950335",
        ErrorMessage = "The expense amount cannot be negative.")]
    public decimal Amount { get; set; }

    [DataType(DataType.Date)]
    public DateTime Date { get; set; }
    public string Description { get; set; } = string.Empty;
    [StringLength(2000)]
    public string? Notes { get; set; }
    public IFormFile? ReceiptAttachment { get; set; }
    public IFormFile? ApprovalAttachment { get; set; }
}

public sealed class ClearExpenseOperationViewModel
{
    public int Id { get; set; }
    public Guid Version { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a bank account.")]
    public int BankAccountId { get; set; }
    public IFormFile? ReceiptAttachment { get; set; }
    public IFormFile? ApprovalAttachment { get; set; }
}

public sealed class UnclearExpenseOperationViewModel
{
    public int Id { get; set; }
    public Guid Version { get; set; }
}

public sealed record ExpenseBankAccountOptionViewModel(
    int Id,
    string DisplayName,
    decimal CurrentBalance);

public sealed class ExpenseEditPageViewModel
{
    public ExpenseDetailsViewModel Expense { get; init; } = new();
    public EditExpenseOperationViewModel Form { get; init; } = new();
    public bool CanEdit => !Expense.IsDone && !Expense.SourceArchived && !Expense.HasPostingHistory;
}

public sealed class ExpensePayPageViewModel
{
    public ExpenseDetailsViewModel Expense { get; init; } = new();
    public ClearExpenseOperationViewModel Form { get; init; } = new();
    public IReadOnlyList<ExpenseBankAccountOptionViewModel> BankAccounts { get; init; } = [];
    public bool CanPay => !Expense.IsDone
                          && !Expense.SourceArchived
                          && !Expense.HasPostingHistory
                          && Expense.Amount > 0;
}

public sealed class ExpenseReversePaymentPageViewModel
{
    public ExpenseDetailsViewModel Expense { get; init; } = new();
    public UnclearExpenseOperationViewModel Form { get; init; } = new();
    public bool CanReverse => Expense.IsPaid
                              && Expense.HasPaymentPosting
                              && !Expense.HasReversalPosting;
}
