using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities;

[Table("ChequeSettlement")]
public sealed class ChequeSettlement : BaseModel, IConcurrencyTracked
{
    public Guid Version { get; set; } = Guid.NewGuid();

    [ForeignKey(nameof(Cheque))]
    public int ChequeId { get; set; }
    public Cheque Cheque { get; set; } = null!;

    [ForeignKey(nameof(Payment))]
    public int? PaymentId { get; set; }
    public Payment? Payment { get; set; }

    public ChequeSettlementMethod Method { get; set; }
    public ChequeSettlementStatus Status { get; set; } = ChequeSettlementStatus.Pending;

    public decimal Amount { get; set; }

    [DataType(DataType.Date)]
    public DateTime PaymentDate { get; set; }

    [DataType(DataType.Date)]
    public DateTime? ClearedDate { get; set; }

    [ForeignKey(nameof(TargetBankAccount))]
    public int? TargetBankAccountId { get; set; }
    public BankAccounts? TargetBankAccount { get; set; }

    [StringLength(200)]
    public string TransferReference { get; set; } = string.Empty;

    [StringLength(200)]
    public string ReceiptNumber { get; set; } = string.Empty;

    [StringLength(500)]
    public string ProofAttachment { get; set; } = string.Empty;

    [StringLength(1000)]
    public string Notes { get; set; } = string.Empty;

    [ForeignKey(nameof(ReplacementCheque))]
    public int? ReplacementChequeId { get; set; }
    public Cheque? ReplacementCheque { get; set; }

    public int? DepositAttemptNumber { get; set; }

    public bool RequiresBankAccountTransaction { get; set; }
}

