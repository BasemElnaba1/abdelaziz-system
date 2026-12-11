using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.ViewModels.Payment;

public sealed class CollectionsIndexViewModel
{
    public IReadOnlyList<ScheduledInstallmentSummaryViewModel> Installments { get; set; } = [];
    public int? FilterProjectId { get; set; }
    public ScheduledInstallmentStatus? FilterStatus { get; set; }
    public IReadOnlyList<Models.Entities.Project> Properties { get; set; } = [];
}

public sealed class ScheduledInstallmentSummaryViewModel
{
    public int Id { get; set; }
    public int ContractId { get; set; }
    public string ContractReference { get; set; } = string.Empty;
    public int ProjectId { get; set; }
    public string PropertyName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string TenantName { get; set; } = string.Empty;
    public int InstallmentNumber { get; set; }
    public DateTime DueDate { get; set; }
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingBalance { get; set; }
    public ScheduledInstallmentStatus Status { get; set; }
    public int TransactionCount { get; set; }
    public int PendingChequeCount { get; set; }
}

public sealed class InstallmentDetailsViewModel
{
    public required ScheduledInstallment Installment { get; set; }
    public required int ProjectId { get; set; }
    public required string PropertyName { get; set; }
    public required string UnitName { get; set; }
    public required string TenantName { get; set; }
    public required string ContractReference { get; set; }
    public IReadOnlyList<PropertyBankAccount> PropertyBankAccounts { get; set; } = [];
    public IReadOnlyList<PropertyBankAccount> PropertyCashAccounts { get; set; } = [];
    public IReadOnlyList<PaymentTransaction> Transactions { get; set; } = [];
    public RecordInstallmentTransactionInput RecordInput { get; set; } = new();
    public ReplaceChequeTransactionInput ReplaceInput { get; set; } = new();
}

public sealed class RecordInstallmentTransactionInput
{
    public int ScheduledInstallmentId { get; set; }

    [Required]
    public TypeOfPayment Method { get; set; } = TypeOfPayment.Cash;

    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; set; }

    [DataType(DataType.Date)]
    public DateTime TransactionDate { get; set; } = DateTime.Today;

    public int? PropertyBankAccountId { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public string ReceiptNumber { get; set; } = string.Empty;

    public string ChequeNumber { get; set; } = string.Empty;
    public string ChequeBankName { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    public DateTime? ChequeDueDate { get; set; }

    public string Notes { get; set; } = string.Empty;
}

public sealed class ReplaceChequeTransactionInput
{
    public int ScheduledInstallmentId { get; set; }
    public int OriginalTransactionId { get; set; }

    [Required]
    public TypeOfPayment NewMethod { get; set; } = TypeOfPayment.Cash;

    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; set; }

    [DataType(DataType.Date)]
    public DateTime PaymentDate { get; set; } = DateTime.Today;

    [DataType(DataType.Date)]
    public DateTime ReturnDate { get; set; } = DateTime.Today;

    public string ReturnReason { get; set; } = "Cheque returned to tenant upon replacement payment";

    public int? PropertyBankAccountId { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public string ReceiptNumber { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
}

public sealed record CollectionsOperationResult(
    bool Succeeded,
    int? TransactionId = null,
    string? ReceiptNumber = null,
    string? Error = null)
{
    public static CollectionsOperationResult Success(int transactionId, string? receiptNumber = null) =>
        new(true, transactionId, receiptNumber);

    public static CollectionsOperationResult Failure(string error) =>
        new(false, null, null, error);
}
