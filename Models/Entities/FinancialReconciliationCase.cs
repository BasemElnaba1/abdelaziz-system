using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Models.Entities;

[Table("FinancialReconciliationCase")]
public sealed class FinancialReconciliationCase : BaseModel, IConcurrencyTracked
{
    public Guid Version { get; set; } = Guid.NewGuid();

    [ForeignKey(nameof(Payment))]
    public int PaymentId { get; set; }
    public Payment Payment { get; set; } = null!;

    [ForeignKey(nameof(Cheque))]
    public int? ChequeId { get; set; }
    public Cheque? Cheque { get; set; }

    public FinancialReconciliationIssueType IssueType { get; set; }
    public FinancialReconciliationDecision ProposedDecision { get; set; }
    public FinancialReconciliationPostingKnowledge PostingKnowledge { get; set; }

    [ForeignKey(nameof(ProposedBankAccount))]
    public int? ProposedBankAccountId { get; set; }
    public BankAccounts? ProposedBankAccount { get; set; }

    [DataType(DataType.Date)]
    public DateTime? ProposedSettlementDate { get; set; }
    [DataType(DataType.Date)]
    public DateTime? ProposedReturnDate { get; set; }
    [StringLength(1000)]
    public string ProposedReturnReason { get; set; } = string.Empty;

    [StringLength(4000)]
    public string Notes { get; set; } = string.Empty;
    public FinancialReconciliationCaseStatus Status { get; set; } = FinancialReconciliationCaseStatus.Draft;

    public DateTime? SubmittedDate { get; set; }
    [StringLength(450)] public string? SubmittedByUser { get; set; }
    public DateTime? ApprovedDate { get; set; }
    [StringLength(450)] public string? ApprovedByUser { get; set; }
    public DateTime? RejectedDate { get; set; }
    [StringLength(450)] public string? RejectedByUser { get; set; }
    [StringLength(2000)] public string RejectionReason { get; set; } = string.Empty;
    public DateTime? CancelledDate { get; set; }
    [StringLength(450)] public string? CancelledByUser { get; set; }

    public decimal SnapshotPaymentAmount { get; set; }
    public State SnapshotPaymentState { get; set; }
    public PaymentWorkflowGeneration? SnapshotWorkflowGeneration { get; set; }
    public int? SnapshotChequeId { get; set; }
    public decimal? SnapshotChequeAmount { get; set; }
    public ChequeStatus? SnapshotChequeStatus { get; set; }
    public int? SnapshotChequeBankAccountId { get; set; }
    public int? SnapshotChequeBankBatchId { get; set; }
    public DateTime? SnapshotChequeSentToBankDate { get; set; }
    public DateTime? SnapshotChequeCollectedDate { get; set; }
    public DateTime? SnapshotChequeReturnedDate { get; set; }
    [StringLength(1000)] public string SnapshotChequeReturnReason { get; set; } = string.Empty;
    public FinancialCollectionStatus SnapshotEvaluatorStatus { get; set; }
    [Required, StringLength(100)] public string SnapshotEvaluatorReasonCode { get; set; } = string.Empty;
    [Required, StringLength(1000)] public string SnapshotEvaluatorReason { get; set; } = string.Empty;
    public int SnapshotSettlementJournalCount { get; set; }
    [Required, StringLength(64)] public string SnapshotSettlementJournalFingerprint { get; set; } = string.Empty;
    public bool SnapshotExecutionFactsCaptured { get; set; }

    public ICollection<FinancialReconciliationEvidence> Evidence { get; set; } =
        new HashSet<FinancialReconciliationEvidence>();
    public FinancialReconciliationExecution? Execution { get; set; }
}
