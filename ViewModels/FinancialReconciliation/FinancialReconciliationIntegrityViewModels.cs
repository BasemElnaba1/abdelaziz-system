using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.FinancialReconciliation;
using HossamFullAuth.ViewModels.Dashboard;

namespace HossamFullAuth.ViewModels.FinancialReconciliation;

public sealed class FinancialReconciliationIntegrityFilter
{
    public FinancialReconciliationIntegrityStatus? IntegrityStatus { get; set; }
    public FinancialReconciliationOutcome? Outcome { get; set; }
    public int? ProjectId { get; set; }
    public int? ContractId { get; set; }
    public int? PaymentId { get; set; }
    public int? ChequeId { get; set; }
    public int? BankAccountId { get; set; }
    public DateTime? ExecutedFrom { get; set; }
    public DateTime? ExecutedTo { get; set; }
    public string Executor { get; set; } = string.Empty;
}

public sealed record FinancialReconciliationIntegritySummaryViewModel(
    int Executed,
    int Healthy,
    int ReviewRequired,
    int CriticalConflicts);

public sealed record FinancialReconciliationIntegrityRowViewModel(
    int ExecutionId,
    int CaseId,
    int PaymentId,
    int? ChequeId,
    FinancialReconciliationOutcome Outcome,
    decimal Amount,
    int? BankAccountId,
    DateTime ExecutedDate,
    string ExecutedBy,
    FinancialReconciliationIntegrityStatus IntegrityStatus,
    FinancialReconciliationIntegrityReasonCode ReasonCode,
    string BusinessMessage,
    FinancialCollectionStatus? EvaluatorStatus);

public sealed record FinancialReconciliationIntegrityIndexViewModel(
    DashboardPageViewModel Navigation,
    FinancialReconciliationIntegrityFilter Filter,
    FinancialReconciliationIntegritySummaryViewModel Summary,
    IReadOnlyList<FinancialReconciliationIntegrityRowViewModel> Records,
    DateTime CheckedAt);

public sealed record FinancialReconciliationIntegrityEvidenceViewModel(
    int Id,
    FinancialReconciliationEvidenceType EvidenceType,
    string OriginalFileName,
    string Notes,
    DateTime CreatedDate,
    string CreatedBy);

public sealed record FinancialReconciliationIntegrityApprovedViewModel(
    int CaseId,
    FinancialReconciliationIssueType IssueType,
    FinancialReconciliationDecision Decision,
    FinancialReconciliationPostingKnowledge PostingKnowledge,
    int? ApprovedBankAccountId,
    DateTime? SettlementDate,
    DateTime? ReturnDate,
    string ReturnReason,
    string ApprovedBy,
    DateTime? ApprovedDate,
    decimal SnapshotAmount,
    State SnapshotPaymentState,
    ChequeStatus? SnapshotChequeStatus,
    IReadOnlyList<FinancialReconciliationIntegrityEvidenceViewModel> Evidence);

public sealed record FinancialReconciliationIntegrityExecutedViewModel(
    int ExecutionId,
    FinancialReconciliationOutcome Outcome,
    string ExecutedBy,
    DateTime ExecutedDate,
    State PaymentStateBefore,
    State PaymentStateAfter,
    ChequeStatus? ChequeStatusBefore,
    ChequeStatus? ChequeStatusAfter,
    int? BankAccountId,
    string? BankAccountName,
    decimal Amount,
    decimal? BankBalanceBefore,
    decimal? BankBalanceAfter,
    int? SettlementJournalId,
    DateTime? SettlementDate,
    DateTime? ReturnDate,
    string ReturnReason);

public sealed record FinancialReconciliationIntegrityDetailsViewModel(
    DashboardPageViewModel Navigation,
    FinancialReconciliationIntegrityResult Evaluation,
    FinancialReconciliationIntegrityApprovedViewModel Approved,
    FinancialReconciliationIntegrityExecutedViewModel Executed,
    int ContractId,
    int? ProjectId,
    string? ProjectName);
