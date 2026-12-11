using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.ViewModels.Report;

public sealed class PropertyAccountsReportViewModel
{
    public int? FilterProjectId { get; set; }
    public PropertyAccountType? FilterAccountType { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }

    public IReadOnlyList<Models.Entities.Project> Properties { get; set; } = [];
    public IReadOnlyList<PropertyAccountSummaryItemViewModel> Accounts { get; set; } = [];

    public decimal TotalCashBalance => Accounts.Where(a => a.AccountType == PropertyAccountType.Cash).Sum(a => a.CurrentBalance);
    public decimal TotalBankBalance => Accounts.Where(a => a.AccountType == PropertyAccountType.Bank).Sum(a => a.CurrentBalance);
    public decimal TotalCollected => Accounts.Sum(a => a.TotalCollected);
    public decimal TotalPendingChequesAmount => Accounts.Sum(a => a.PendingChequesAmount);
    public int TotalPendingChequesCount => Accounts.Sum(a => a.PendingChequesCount);
}

public sealed class PropertyAccountSummaryItemViewModel
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public string PropertyName { get; set; } = string.Empty;
    public int BankAccountId { get; set; }
    public PropertyAccountType AccountType { get; set; }
    public string AccountName { get; set; } = string.Empty;
    public string BankName { get; set; } = string.Empty;
    public string AccountNumberOrIban { get; set; } = string.Empty;
    public string Branch { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }

    public decimal CurrentBalance { get; set; }
    public decimal TotalCollected { get; set; }
    public int PendingChequesCount { get; set; }
    public decimal PendingChequesAmount { get; set; }

    public IReadOnlyList<PropertyAccountTransactionRowViewModel> Transactions { get; set; } = [];
}

public sealed class PropertyAccountTransactionRowViewModel
{
    public int TransactionId { get; set; }
    public int ScheduledInstallmentId { get; set; }
    public int InstallmentNumber { get; set; }
    public int ContractId { get; set; }
    public string ContractReference { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string TenantName { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
    public TypeOfPayment Method { get; set; }
    public PaymentTransactionStatus Status { get; set; }
    public decimal Amount { get; set; }
    public string ReferenceOrChequeNumber { get; set; } = string.Empty;
    public string ReceiptNumber { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
}
