using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities;

[Table("PaymentTransaction")]
public class PaymentTransaction : BaseModel, IConcurrencyTracked
{
    public Guid Version { get; set; } = Guid.NewGuid();

    [ForeignKey(nameof(ScheduledInstallment))]
    public int ScheduledInstallmentId { get; set; }
    public ScheduledInstallment ScheduledInstallment { get; set; } = null!;

    public TypeOfPayment Method { get; set; }
    public PaymentTransactionStatus Status { get; set; } = PaymentTransactionStatus.Pending;

    public decimal Amount { get; set; }

    [DataType(DataType.Date)]
    public DateTime TransactionDate { get; set; }

    [StringLength(120)]
    public string ReceiptNumber { get; set; } = string.Empty;

    [StringLength(200)]
    public string ReferenceNumber { get; set; } = string.Empty;

    [ForeignKey(nameof(PropertyBankAccount))]
    public int? PropertyBankAccountId { get; set; }
    public PropertyBankAccount? PropertyBankAccount { get; set; }

    [ForeignKey(nameof(Cheque))]
    public int? ChequeId { get; set; }
    public Cheque? Cheque { get; set; }

    [StringLength(120)]
    public string ChequeNumber { get; set; } = string.Empty;

    [StringLength(150)]
    public string ChequeBankName { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    public DateTime? ChequeDueDate { get; set; }

    [DataType(DataType.Date)]
    public DateTime? ReturnedDate { get; set; }

    [StringLength(500)]
    public string ReturnReason { get; set; } = string.Empty;

    [ForeignKey(nameof(ReplacedByTransaction))]
    public int? ReplacedByTransactionId { get; set; }
    public PaymentTransaction? ReplacedByTransaction { get; set; }

    public bool RequiresBankAccountTransaction { get; set; }

    [StringLength(1000)]
    public string Notes { get; set; } = string.Empty;
}
