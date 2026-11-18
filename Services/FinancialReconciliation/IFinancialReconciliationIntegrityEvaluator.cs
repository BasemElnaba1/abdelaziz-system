using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Services.FinancialReconciliation;

public interface IFinancialReconciliationIntegrityEvaluator
{
    Task<FinancialReconciliationIntegrityResult?> EvaluateAsync(
        int executionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<int, FinancialReconciliationIntegrityResult>> EvaluateManyAsync(
        IReadOnlyCollection<int> executionIds,
        CancellationToken cancellationToken = default);
}

public sealed record FinancialReconciliationIntegrityIssue(
    FinancialReconciliationIntegrityReasonCode ReasonCode,
    FinancialReconciliationIntegrityStatus Status,
    string BusinessMessage);

public sealed record FinancialReconciliationIntegrityCurrentState(
    State? PaymentState,
    TypeOfPayment? PaymentMethod,
    PaymentWorkflowGeneration? WorkflowGeneration,
    int? CurrentChequeId,
    ChequeStatus? ChequeStatus,
    DateTime? ChequeSettlementDate,
    DateTime? ChequeReturnDate,
    string ChequeReturnReason,
    int? ChequeBankAccountId,
    int SettlementJournalCount,
    FinancialCollectionStatus? EvaluatorStatus,
    string EvaluatorReasonCode,
    string EvaluatorReason);

public sealed record FinancialReconciliationIntegrityResult(
    FinancialReconciliationIntegrityStatus Status,
    IReadOnlyList<FinancialReconciliationIntegrityIssue> Issues,
    int ExecutionId,
    int CaseId,
    int PaymentId,
    int? ChequeId,
    int? BankAccountId,
    int? SettlementJournalId,
    FinancialReconciliationDecision Decision,
    FinancialReconciliationOutcome Outcome,
    decimal Amount,
    DateTime ExecutedDate,
    string ExecutedBy,
    FinancialCollectionStatus? EvaluatorStatus,
    string ExpectedStateSummary,
    string ActualStateSummary,
    FinancialReconciliationIntegrityCurrentState CurrentState,
    DateTime CheckedAt)
{
    public bool IsHealthy => Status == FinancialReconciliationIntegrityStatus.Healthy;
    public FinancialReconciliationIntegrityReasonCode ReasonCode =>
        Issues.Count == 0 ? FinancialReconciliationIntegrityReasonCode.None : Issues[0].ReasonCode;
    public string BusinessMessage => Issues.Count == 0
        ? "Execution evidence remains consistent with the approved decision and current financial state."
        : Issues[0].BusinessMessage;
}
