using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Account;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.ViewModels.Cheque;

public enum ChequeBankBatchStatus
{
    Submitted,
    PartiallyProcessed,
    Completed
}

public sealed class CreateChequeBankBatchViewModel
{
    [Display(Name = "Bank Receipt Image / PDF")]
    public IFormFile? BankReceiptAttachment { get; set; }
    [MinLength(1, ErrorMessage = "Select at least one eligible cheque.")]
    public int[] ChequeIds { get; set; } = [];
    public Dictionary<int, Guid> ChequeVersions { get; set; } = [];

    [Display(Name = "Bank Account")]
    public int? BankAccountId { get; set; }
    public string BankAccountName { get; set; } = string.Empty;

    [Required, DataType(DataType.Date), Display(Name = "Submission Date")]
    public DateTime? SubmissionDate { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    public IReadOnlyList<ChequeBankBatchLineViewModel> Cheques { get; set; } = [];
    public IReadOnlyList<BankAccountSelectionOptionViewModel> BankAccounts { get; set; } = [];
    public decimal TotalAmount => Cheques.Sum(cheque => cheque.Amount);
}

public sealed record ChequeBankBatchLineViewModel(
    int Id,
    string ChequeNo,
    string PayerName,
    string IssuingBank,
    DateTime? DueDate,
    decimal Amount,
    ChequeStatus Status,
    string ReturnReason = "");

public sealed record ChequeBankBatchListItemViewModel(
    int Id,
    string BatchNumber,
    DateTime SubmissionDate,
    string BankAccountName,
    int ChequeCount,
    decimal TotalAmount,
    ChequeBankBatchStatus Status);

public sealed class ChequeBankBatchDetailsViewModel
{
    public int Id { get; set; }
    public Guid Version { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public DateTime SubmissionDate { get; set; }
    public string BankAccountName { get; set; } = string.Empty;
    public string SubmittedBy { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public string? BankReceiptReference { get; set; }
    public DateTime? BankReceiptDate { get; set; }
    public bool HasBankReceiptAttachment { get; set; }
    public IReadOnlyList<ChequeBankBatchLineViewModel> Cheques { get; set; } = [];
    public int ChequeCount => Cheques.Count;
    public decimal TotalAmount => Cheques.Sum(cheque => cheque.Amount);
    public int PendingCount => Cheques.Count(cheque => cheque.Status == ChequeStatus.SentToBank);
    public decimal PendingAmount => Cheques.Where(cheque => cheque.Status == ChequeStatus.SentToBank).Sum(cheque => cheque.Amount);
    public int WithdrawnCount => Cheques.Count(cheque => cheque.Status == ChequeStatus.Withdrawn);
    public decimal WithdrawnAmount => Cheques.Where(cheque => cheque.Status == ChequeStatus.Withdrawn).Sum(cheque => cheque.Amount);
    public int ReturnedCount => Cheques.Count(cheque => cheque.Status == ChequeStatus.Returned);
    public decimal ReturnedAmount => Cheques.Where(cheque => cheque.Status == ChequeStatus.Returned).Sum(cheque => cheque.Amount);
    public ChequeBankBatchStatus Status => PendingCount == ChequeCount
        ? ChequeBankBatchStatus.Submitted
        : PendingCount == 0
            ? ChequeBankBatchStatus.Completed
            : ChequeBankBatchStatus.PartiallyProcessed;
}

public sealed class ChequeBankBatchReceiptUpdateViewModel
{
    public int Id { get; set; }
    public Guid Version { get; set; }
    public string BatchNumber { get; set; } = string.Empty;

    [StringLength(150), Display(Name = "Bank Receipt Reference")]
    public string BankReceiptReference { get; set; } = string.Empty;

    [DataType(DataType.Date), Display(Name = "Bank Receipt Date")]
    public DateTime? BankReceiptDate { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    [Display(Name = "Bank Receipt Image / PDF")]
    public IFormFile? BankReceiptAttachment { get; set; }

    public bool HasExistingAttachment { get; set; }
}

public sealed record ChequeBankBatchOperationResult(
    ChequeOperationStatus Status,
    int? BatchId = null,
    string? Error = null)
{
    public bool Succeeded => Status == ChequeOperationStatus.Succeeded;
}
