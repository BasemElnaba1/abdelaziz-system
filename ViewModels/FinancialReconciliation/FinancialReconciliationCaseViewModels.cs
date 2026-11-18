using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.UI;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.ViewModels.FinancialReconciliation;

public sealed class FinancialReconciliationDecisionForm
{
    public int CaseId { get; set; }
    [Required] public Guid Version { get; set; }
    [Required] public FinancialReconciliationIssueType IssueType { get; set; }
    [Required] public FinancialReconciliationDecision ProposedDecision { get; set; }
    [Required] public FinancialReconciliationPostingKnowledge PostingKnowledge { get; set; }
    [Display(Name = "Proposed destination account for approved reconciliation")]
    public int? ProposedBankAccountId { get; set; }
    [DataType(DataType.Date)] public DateTime? ProposedSettlementDate { get; set; }
    [DataType(DataType.Date)] public DateTime? ProposedReturnDate { get; set; }
    [StringLength(1000)] public string? ProposedReturnReason { get; set; }
    [StringLength(4000)] public string? Notes { get; set; }
}

public sealed class FinancialReconciliationEvidenceUploadForm
{
    public int CaseId { get; set; }
    [Required] public Guid Version { get; set; }
    [Required] public FinancialReconciliationEvidenceType EvidenceType { get; set; }
    [Required] public IFormFile? File { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
}

public class FinancialReconciliationTransitionForm
{
    public int CaseId { get; set; }
    [Required] public Guid Version { get; set; }
}

public sealed class FinancialReconciliationRejectionForm : FinancialReconciliationTransitionForm
{
    [Required, StringLength(2000, MinimumLength = 5)]
    public string RejectionReason { get; set; } = string.Empty;
}

public enum FinancialReconciliationCaseOperationStatus
{
    Succeeded,
    NotFound,
    Unauthorized,
    NotReviewCandidate,
    DuplicateActiveCase,
    InvalidTransition,
    ValidationFailed,
    StaleCase,
    ConcurrencyConflict,
    SeparationOfDutiesViolation
}

public sealed record FinancialReconciliationCaseOperationResult(
    FinancialReconciliationCaseOperationStatus Status,
    string? Error = null,
    int? CaseId = null)
{
    public bool Succeeded => Status == FinancialReconciliationCaseOperationStatus.Succeeded;
    public static FinancialReconciliationCaseOperationResult Success(int id) =>
        new(FinancialReconciliationCaseOperationStatus.Succeeded, CaseId: id);
}

public sealed record FinancialReconciliationCaseLinkViewModel(
    int Id,
    FinancialReconciliationCaseStatus Status,
    FinancialReconciliationDecision ProposedDecision,
    bool IsActive)
{
    public string StatusLabel => FinancialUiPresentation.ReconciliationCase(Status).Label;
}

public sealed record FinancialReconciliationEvidenceViewModel(
    int Id,
    FinancialReconciliationEvidenceType EvidenceType,
    string OriginalFileName,
    string ContentType,
    string Notes,
    DateTime UploadedDate,
    string UploadedBy);

public sealed record FinancialReconciliationCaseSnapshotViewModel(
    decimal PaymentAmount,
    State PaymentState,
    string WorkflowGeneration,
    int? ChequeId,
    decimal? ChequeAmount,
    ChequeStatus? ChequeStatus,
    int? ChequeBankAccountId,
    int? ChequeBankBatchId,
    DateTime? ChequeSentToBankDate,
    DateTime? ChequeCollectedDate,
    DateTime? ChequeReturnedDate,
    string ChequeReturnReason,
    string EvaluatorStatus,
    string EvaluatorReasonCode,
    string EvaluatorReason,
    int SettlementJournalCount);

public sealed record FinancialReconciliationExecutionViewModel(
    int Id,
    FinancialReconciliationOutcome Outcome,
    decimal Amount,
    DateTime? ConfirmedSettlementDate,
    DateTime? ConfirmedReturnDate,
    string ConfirmedReturnReason,
    int? BankAccountId,
    string? BankAccountName,
    int? SettlementJournalId,
    State PaymentStateBefore,
    State PaymentStateAfter,
    ChequeStatus? ChequeStatusBefore,
    ChequeStatus? ChequeStatusAfter,
    decimal? BankBalanceBefore,
    decimal? BankBalanceAfter,
    DateTime ExecutedDate,
    string ExecutedBy);

public sealed record FinancialReconciliationCurrentStateViewModel(
    decimal PaymentAmount,
    State PaymentState,
    string WorkflowGeneration,
    int? ChequeId,
    decimal? ChequeAmount,
    ChequeStatus? ChequeStatus,
    string EvaluatorStatus,
    string EvaluatorReasonCode,
    int SettlementJournalCount);

public sealed record FinancialReconciliationCaseDetailsViewModel(
    DashboardPageViewModel Navigation,
    int Id,
    Guid Version,
    int PaymentId,
    int? ChequeId,
    FinancialReconciliationCaseStatus Status,
    string StatusLabel,
    DateTime CreatedDate,
    string CreatedBy,
    DateTime? SubmittedDate,
    string? SubmittedBy,
    DateTime? ApprovedDate,
    string? ApprovedBy,
    DateTime? RejectedDate,
    string? RejectedBy,
    string RejectionReason,
    DateTime? CancelledDate,
    string? CancelledBy,
    FinancialReconciliationIssueType IssueType,
    FinancialReconciliationDecision ProposedDecision,
    FinancialReconciliationPostingKnowledge PostingKnowledge,
    int? ProposedBankAccountId,
    string? ProposedBankAccountName,
    DateTime? ProposedSettlementDate,
    DateTime? ProposedReturnDate,
    string ProposedReturnReason,
    string Notes,
    FinancialReconciliationCaseSnapshotViewModel Snapshot,
    FinancialReconciliationCurrentStateViewModel CurrentState,
    bool IsStale,
    IReadOnlyList<string> StaleReasons,
    IReadOnlyList<FinancialReconciliationEvidenceViewModel> Evidence,
    IReadOnlyList<ReconciliationFilterOption> BankAccounts,
    bool CanEdit,
    bool CanUploadEvidence,
    bool CanSubmit,
    bool CanApprove,
    bool CanReject,
    bool CanCancel,
    bool ApprovalBlockedBySeparationOfDuties,
    bool CanReviewExecution,
    string? ExecutionUnavailableReason,
    FinancialReconciliationExecutionViewModel? Execution,
    FinancialReconciliationDecisionForm DecisionForm,
    FinancialReconciliationEvidenceUploadForm EvidenceForm,
    FinancialReconciliationTransitionForm TransitionForm,
    FinancialReconciliationRejectionForm RejectionForm);

public sealed record FinancialReconciliationEvidenceDownload(
    string StorageKey,
    string OriginalFileName);
