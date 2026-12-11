using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities;

[Table("ScheduledInstallment")]
public class ScheduledInstallment : BaseModel, IConcurrencyTracked
{
    public Guid Version { get; set; } = Guid.NewGuid();

    [ForeignKey(nameof(Contract))]
    public int ContractId { get; set; }
    public Contract Contract { get; set; } = null!;

    [ForeignKey(nameof(LegacyPayment))]
    public int? LegacyPaymentId { get; set; }
    public Payment? LegacyPayment { get; set; }

    public int InstallmentNumber { get; set; }

    [DataType(DataType.Date)]
    public DateTime DueDate { get; set; }

    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }

    public ScheduledInstallmentStatus Status { get; set; } = ScheduledInstallmentStatus.Due;

    [StringLength(1000)]
    public string Notes { get; set; } = string.Empty;

    [ForeignKey(nameof(LegalCase))]
    public int? LegalCaseId { get; set; }
    public LegalCase? LegalCase { get; set; }

    public DateTime? VoidedAt { get; set; }

    [StringLength(1000)]
    public string VoidReason { get; set; } = string.Empty;

    public ICollection<PaymentTransaction> Transactions { get; set; } = new List<PaymentTransaction>();

    [NotMapped]
    public decimal RemainingBalance => Math.Max(0m, Amount - PaidAmount);
}
