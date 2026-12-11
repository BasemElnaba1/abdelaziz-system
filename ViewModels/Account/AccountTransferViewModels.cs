using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.ViewModels.Account;

public sealed record AccountTransferOperationResult(
    bool Succeeded,
    int? TransferId = null,
    string? Error = null)
{
    public static AccountTransferOperationResult Success(int transferId) => new(true, transferId);
    public static AccountTransferOperationResult Failure(string error) => new(false, null, error);
}

public sealed class CreateAccountTransferInput
{
    public int? ProjectId { get; set; }

    [Required]
    public int FromAccountId { get; set; }

    [Required]
    public int ToAccountId { get; set; }

    [Range(0.01, double.MaxValue, ErrorMessage = "Enter a transfer amount greater than zero.")]
    public decimal Amount { get; set; }

    [DataType(DataType.Date)]
    public DateTime TransferDate { get; set; } = DateTime.Today;

    [StringLength(200)]
    public string? ReferenceNumber { get; set; }

    public IFormFile? Attachment { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }
}

public sealed class AccountTransferWorkspaceViewModel
{
    public int? FilterProjectId { get; set; }
    public int? FilterAccountId { get; set; }
    public AccountTransferStatus? FilterStatus { get; set; }

    public IReadOnlyList<PropertyCashBoxSummaryViewModel> PropertySummaries { get; set; } = [];
    public IReadOnlyList<BankAccountOptionItem> RealBankAccounts { get; set; } = [];
    public IReadOnlyList<BankAccountOptionItem> AllFilterAccounts { get; set; } = [];
    public IReadOnlyList<PropertyFilterOptionItem> FilterProperties { get; set; } = [];
    public IReadOnlyList<AccountTransferRowViewModel> Transfers { get; set; } = [];

    public decimal TotalCashOnHand => PropertySummaries.Sum(p => p.CashBoxBalance);
    public decimal TotalPrimaryBankBalance => PropertySummaries.Sum(p => p.PrimaryBankBalance);
}

public sealed record PropertyFilterOptionItem(int Id, string Name);

public sealed record BankAccountOptionItem(
    int Id,
    string AccountName,
    PropertyAccountType AccountType,
    string BankName,
    decimal CurrentBalance);

public sealed class PropertyCashBoxSummaryViewModel
{
    public int ProjectId { get; set; }
    public string PropertyName { get; set; } = string.Empty;

    public int? PrimaryBankAccountId { get; set; }
    public string? PrimaryBankAccountName { get; set; }
    public decimal PrimaryBankBalance { get; set; }

    public int? CashBoxAccountId { get; set; }
    public string? CashBoxAccountName { get; set; }
    public decimal CashBoxBalance { get; set; }

    public bool HasCashBox => CashBoxAccountId.HasValue;
}

public sealed class AccountTransferRowViewModel
{
    public int Id { get; set; }
    public int? ProjectId { get; set; }
    public string PropertyName { get; set; } = string.Empty;
    public int FromAccountId { get; set; }
    public string FromAccountName { get; set; } = string.Empty;
    public int ToAccountId { get; set; }
    public string ToAccountName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime TransferDate { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public string AttachmentPath { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public AccountTransferStatus Status { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string? ReversedByName { get; set; }
    public DateTime? ReversedAt { get; set; }
    public string ReversalReason { get; set; } = string.Empty;
}
