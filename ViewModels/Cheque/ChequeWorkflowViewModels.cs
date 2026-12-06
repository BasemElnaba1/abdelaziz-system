using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Account;

namespace HossamFullAuth.ViewModels.Cheque;

public enum ChequeWorkflowOperation
{
    SendToBank,
    Withdraw,
    Return
}

public sealed class ChequeWorkflowViewModel
{
    [Display(Name = "Proof Image / PDF")]
    public Microsoft.AspNetCore.Http.IFormFile? ProofAttachment { get; set; }
    public int Id { get; set; }
    public Guid Version { get; set; }
    public Guid? LinkedPaymentVersion { get; set; }
    public Guid? BankAccountVersion { get; set; }
    public string ChequeNo { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public ChequeStatus CurrentStatus { get; set; }
    public ChequeWorkflowOperation Operation { get; set; }

    [Required]
    [DataType(DataType.Date)]
    [Display(Name = "Processing Date")]
    public DateTime? OperationDate { get; set; }

    [Display(Name = "Bank Account")]
    public int? BankAccountId { get; set; }
    public string BankAccountName { get; set; } = string.Empty;

    [Display(Name = "Return Reason Category")]
    [StringLength(100)]
    public string? ReturnReasonCategory { get; set; }

    [Display(Name = "Return Reason / Notes")]
    [StringLength(1000)]
    public string? ReturnReason { get; set; }

    [Display(Name = "Bounce Fee (AED)")]
    [Range(0, 999999999, ErrorMessage = "Bounce fee cannot be negative.")]
    public decimal BounceFee { get; set; }

    [Display(Name = "Return Notes")]
    [StringLength(1000)]
    public string? ReturnNotes { get; set; }

    public int DepositAttemptCount { get; set; }

    public IReadOnlyList<BankAccountSelectionOptionViewModel> BankAccounts { get; set; } = [];
}

public enum ChequeOperationStatus
{
    Succeeded,
    NotFound,
    InvalidTransition,
    ValidationFailed,
    ConcurrencyConflict
}

public sealed record ChequeOperationResult(
    ChequeOperationStatus Status,
    string? Error = null,
    string? NotificationWarning = null)
{
    public bool Succeeded => Status == ChequeOperationStatus.Succeeded;
}

public sealed record ChequeSettlementJournalViewModel(
    int Id,
    int ChequeId,
    int PaymentId,
    int BankAccountId,
    string BankAccountName,
    decimal Amount,
    ChequeSettlementType SettlementType,
    DateTime SettlementDate,
    DateTime CreatedDate);

public sealed record ChequeRelatedRecordRow(
    int? PaymentId,
    int ContractId,
    string ContractReference,
    int TenantId,
    string TenantName,
    string ProjectName,
    string UnitName,
    DateTime? DueDate);
