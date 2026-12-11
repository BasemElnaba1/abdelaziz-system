using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities;

[Table("LegalCase")]
public class LegalCase : BaseModel, IConcurrencyTracked
{
    public Guid Version { get; set; } = Guid.NewGuid();

    [ForeignKey(nameof(Contract))]
    public int ContractId { get; set; }
    public Contract Contract { get; set; } = null!;

    [StringLength(120)]
    public string CaseNumber { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    public DateTime OpenedDate { get; set; }

    public LegalCaseStatus Status { get; set; } = LegalCaseStatus.Open;

    public decimal FrozenTotalSnapshot { get; set; }
    public decimal RecoveredAmount { get; set; }
    public decimal BadDebtAmount { get; set; }

    [DataType(DataType.Date)]
    public DateTime? JudgmentDate { get; set; }

    [StringLength(2000)]
    public string JudgmentSummary { get; set; } = string.Empty;

    [StringLength(2000)]
    public string Notes { get; set; } = string.Empty;

    public DateTime? ClosedAt { get; set; }

    public bool UnitReleasedAtEscalation { get; set; }

    [StringLength(450)]
    public string CreatedByUserId { get; set; } = string.Empty;

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<ScheduledInstallment> ScheduledInstallments { get; set; } = new List<ScheduledInstallment>();
}
