using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities;

[Table("FinancialReconciliationEvidence")]
public sealed class FinancialReconciliationEvidence : BaseModel
{
    [ForeignKey(nameof(ReconciliationCase))]
    public int ReconciliationCaseId { get; set; }
    public FinancialReconciliationCase ReconciliationCase { get; set; } = null!;

    public FinancialReconciliationEvidenceType EvidenceType { get; set; }
    [Required, StringLength(500)] public string StorageKey { get; set; } = string.Empty;
    [Required, StringLength(255)] public string OriginalFileName { get; set; } = string.Empty;
    [Required, StringLength(100)] public string ContentType { get; set; } = string.Empty;
    [StringLength(1000)] public string Notes { get; set; } = string.Empty;
}
