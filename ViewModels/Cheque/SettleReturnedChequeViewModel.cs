using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Account;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.ViewModels.Cheque;

public sealed record ChequeSettlementItemViewModel(
    int Id,
    ChequeSettlementMethod Method,
    ChequeSettlementStatus Status,
    decimal Amount,
    DateTime PaymentDate,
    DateTime? ClearedDate,
    int? TargetBankAccountId,
    string TargetBankAccountName,
    string TransferReference,
    string ReceiptNumber,
    int? ReplacementChequeId,
    string ReplacementChequeNo,
    ChequeStatus? ReplacementChequeStatus,
    int? DepositAttemptNumber,
    bool HasProofAttachment,
    string Notes);

public sealed record ChequeReplacementLinkViewModel(
    int Id,
    string ChequeNo,
    string BankName,
    decimal Amount,
    ChequeStatus Status,
    DateTime? DueDate);

public sealed class SettleReturnedChequeViewModel
{
    public int ChequeId { get; set; }
    public Guid ChequeVersion { get; set; }
    public Guid? LinkedPaymentVersion { get; set; }

    public string ChequeNo { get; set; } = string.Empty;
    public string BankName { get; set; } = string.Empty;
    public decimal OriginalAmount { get; set; }
    public decimal BounceFee { get; set; }
    public decimal TotalDue { get; set; }
    public decimal TotalSettled { get; set; }
    public decimal PendingReplacementTotal { get; set; }
    public decimal RemainingBalance { get; set; }
    public decimal AvailableToAllocate { get; set; }
    public int DepositAttemptCount { get; set; }
    public DateTime? ReturnedDate { get; set; }
    public string ReturnReason { get; set; } = string.Empty;
    public string ReturnNotes { get; set; } = string.Empty;
    public int? DefaultBankAccountId { get; set; }
    public string DefaultBankAccountName { get; set; } = string.Empty;
    public int? DefaultCashAccountId { get; set; }
    public string DefaultCashAccountName { get; set; } = string.Empty;
    public bool CanRedeposit { get; set; }

    [Required]
    public ChequeSettlementMethod Method { get; set; } = ChequeSettlementMethod.BankTransfer;

    [Display(Name = "Settlement Amount (AED)")]
    [Range(0.01, 999999999, ErrorMessage = "Enter an amount greater than 0.")]
    public decimal? Amount { get; set; }

    [Display(Name = "Payment / Deposit Date")]
    [DataType(DataType.Date)]
    public DateTime? PaymentDate { get; set; }

    [Display(Name = "Target Project Bank Account")]
    public int? TargetBankAccountId { get; set; }

    [Display(Name = "Transfer Reference")]
    [StringLength(200)]
    public string? TransferReference { get; set; }

    [Display(Name = "Receipt Number")]
    [StringLength(200)]
    public string? ReceiptNumber { get; set; }

    [Display(Name = "Replacement Cheque Number")]
    [StringLength(100)]
    public string? ReplacementChequeNo { get; set; }

    [Display(Name = "Issuing Bank")]
    [StringLength(200)]
    public string? ReplacementBankName { get; set; }

    [Display(Name = "Cheque Due Date")]
    [DataType(DataType.Date)]
    public DateTime? ReplacementDueDate { get; set; }

    [Display(Name = "Proof / Receipt (optional)")]
    public IFormFile? ProofAttachment { get; set; }

    [Display(Name = "Notes")]
    [StringLength(1000)]
    public string? Notes { get; set; }

    public IReadOnlyList<ChequeSettlementItemViewModel> ExistingSettlements { get; set; } = [];
    public IReadOnlyList<BankAccountSelectionOptionViewModel> BankAccounts { get; set; } = [];
}
