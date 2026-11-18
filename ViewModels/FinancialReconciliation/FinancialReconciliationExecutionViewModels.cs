using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Dashboard;

namespace HossamFullAuth.ViewModels.FinancialReconciliation;

public sealed class FinancialReconciliationExecutionForm
{
    public int CaseId { get; set; }
    [Required] public Guid CaseVersion { get; set; }
    [Required] public Guid PaymentVersion { get; set; }
    public Guid? ChequeVersion { get; set; }
    public Guid? BankAccountVersion { get; set; }
    [Range(typeof(bool), "true", "true", ErrorMessage = "Explicit execution confirmation is required.")]
    public bool ConfirmExecution { get; set; }
}

public enum FinancialReconciliationExecutionOperationStatus
{
    Succeeded,
    NotFound,
    Unauthorized,
    NotApproved,
    NonExecutableDecision,
    AlreadyExecuted,
    ValidationFailed,
    StaleCase,
    ConcurrencyConflict
}

public sealed record FinancialReconciliationExecutionOperationResult(
    FinancialReconciliationExecutionOperationStatus Status,
    string? Error = null,
    int? ExecutionId = null)
{
    public bool Succeeded => Status == FinancialReconciliationExecutionOperationStatus.Succeeded;
}

public sealed record FinancialReconciliationExecutionPreviewViewModel(
    DashboardPageViewModel Navigation,
    int CaseId,
    int PaymentId,
    int? ChequeId,
    FinancialReconciliationDecision Decision,
    FinancialReconciliationOutcome? Outcome,
    decimal Amount,
    State CurrentPaymentState,
    State ProposedPaymentState,
    ChequeStatus? CurrentChequeStatus,
    ChequeStatus? ProposedChequeStatus,
    int? BankAccountId,
    string? BankAccountName,
    decimal? CurrentBankBalance,
    decimal BankBalanceChange,
    DateTime? ConfirmedSettlementDate,
    DateTime? ConfirmedReturnDate,
    string ConfirmedReturnReason,
    IReadOnlyList<FinancialReconciliationEvidenceType> EvidenceTypes,
    string ApprovedBy,
    DateTime ApprovedDate,
    bool WillCreateSettlementJournal,
    bool CanExecute,
    string? BlockReason,
    FinancialReconciliationExecutionForm Form);

public sealed record FinancialReconciliationHistoryRowViewModel(
    int CaseId,
    int PaymentId,
    int? ChequeId,
    FinancialReconciliationCaseStatus Status,
    FinancialReconciliationDecision Decision,
    FinancialReconciliationOutcome? Outcome,
    decimal Amount,
    DateTime CaseCreatedDate,
    DateTime? ApprovedDate,
    DateTime? ExecutedDate,
    string? ExecutedBy);

public sealed record FinancialReconciliationHistoryViewModel(
    DashboardPageViewModel Navigation,
    IReadOnlyList<FinancialReconciliationHistoryRowViewModel> Records);
