using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.ViewModels.UI;

/// <summary>Friendly, presentation-only labels for reconciliation case details.</summary>
public static class ReconciliationCasePresentation
{
    public static string ReviewGroup(string? workflowGeneration) =>
        string.Equals(workflowGeneration, "V2", StringComparison.OrdinalIgnoreCase)
            ? "Current Workflow Integrity Review"
            : "Historical Review";

    public static string Issue(FinancialReconciliationIssueType issue) => issue switch
    {
        FinancialReconciliationIssueType.LegacyCollectionUnverified => "Historical Collection Unverified",
        FinancialReconciliationIssueType.LegacyChequeStatusConflict => "Legacy Cheque Status Conflict",
        FinancialReconciliationIssueType.LegacyPlaceholderCheque => "Legacy Placeholder Cheque",
        FinancialReconciliationIssueType.MissingSettlementEvidence => "Missing Settlement Evidence",
        FinancialReconciliationIssueType.PaymentChequeStateConflict => "Payment / Cheque State Conflict",
        FinancialReconciliationIssueType.BankAccountConflict => "Bank Account Conflict",
        FinancialReconciliationIssueType.AmountMismatch => "Amount Mismatch",
        FinancialReconciliationIssueType.MultipleFinancialOwners => "Multiple Financial Owners",
        FinancialReconciliationIssueType.ReturnedStateConflict => "Returned State Conflict",
        FinancialReconciliationIssueType.MethodRelationshipConflict => "Payment Method Relationship Conflict",
        FinancialReconciliationIssueType.UnknownWorkflowProvenance => "Unknown Payment Origin",
        _ => "Other Review Issue"
    };

    public static string Decision(FinancialReconciliationDecision decision) => decision switch
    {
        FinancialReconciliationDecision.NoDecision => "No Decision",
        FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted => "Confirm Historical Clearance — Already Posted",
        FinancialReconciliationDecision.ConfirmClearanceRequiresPosting => "Confirm Clearance — Posting Required",
        FinancialReconciliationDecision.ConfirmChequeReturned => "Confirm Cheque Returned",
        FinancialReconciliationDecision.ConfirmNoPhysicalChequeExists => "Confirm No Physical Cheque Exists",
        FinancialReconciliationDecision.ConfirmCurrentStateIsCorrect => "Confirm Current State Is Correct",
        FinancialReconciliationDecision.RequiresFurtherEvidence => "Requires Further Evidence",
        FinancialReconciliationDecision.RejectReconciliation => "Reject Reconciliation",
        _ => decision.ToString()
    };

    public static string PostingKnowledge(FinancialReconciliationPostingKnowledge knowledge) => knowledge switch
    {
        FinancialReconciliationPostingKnowledge.ConfirmedAlreadyPosted => "Confirmed Already Posted",
        FinancialReconciliationPostingKnowledge.ConfirmedNotPosted => "Confirmed Not Posted",
        FinancialReconciliationPostingKnowledge.NotApplicable => "Not Applicable",
        _ => "Unknown"
    };

    public static string EvidenceType(FinancialReconciliationEvidenceType type) => type switch
    {
        FinancialReconciliationEvidenceType.BankStatement => "Bank Statement",
        FinancialReconciliationEvidenceType.BankReceipt => "Bank Receipt",
        FinancialReconciliationEvidenceType.ChequeCopy => "Cheque Copy",
        FinancialReconciliationEvidenceType.ReturnDocument => "Return Document",
        FinancialReconciliationEvidenceType.CollectionProof => "Collection Proof",
        FinancialReconciliationEvidenceType.AccountantConfirmation => "Accountant Confirmation",
        _ => "Other Evidence"
    };

    public static string ExecutionOutcome(FinancialReconciliationOutcome outcome) => outcome switch
    {
        FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted => "Historical Collection Confirmed — Already Posted",
        FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation => "Collection Posted During Reconciliation",
        FinancialReconciliationOutcome.ConfirmedReturned => "Cheque Return Confirmed",
        FinancialReconciliationOutcome.PlaceholderRemovedNoCollection => "Placeholder Removed — No Collection",
        _ => outcome.ToString()
    };

    public static string ExecutionExplanation(FinancialReconciliationOutcome outcome) => outcome switch
    {
        FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted =>
            "The historical collection was confirmed. No second bank posting occurred during reconciliation.",
        FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation =>
            "The confirmed collection was posted to the approved Bank Account during reconciliation.",
        FinancialReconciliationOutcome.ConfirmedReturned =>
            "The cheque return was confirmed. No bank credit occurred.",
        FinancialReconciliationOutcome.PlaceholderRemovedNoCollection =>
            "The placeholder relationship was removed. No collection was recorded.",
        _ => "The approved reconciliation was executed."
    };

    public static string ExecutionReviewOutcome(FinancialReconciliationOutcome outcome) => outcome switch
    {
        FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted => "Historical Collection Confirmed",
        FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation => "Collection Confirmed and Posted",
        FinancialReconciliationOutcome.ConfirmedReturned => "Returned Cheque Confirmed",
        FinancialReconciliationOutcome.PlaceholderRemovedNoCollection => "Legacy Placeholder Removed",
        _ => outcome.ToString()
    };

    public static string ExecutionReviewEffect(FinancialReconciliationOutcome outcome) => outcome switch
    {
        FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted =>
            "No new Bank Account posting will occur.",
        FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation =>
            "Execution will credit the approved Bank Account.",
        FinancialReconciliationOutcome.ConfirmedReturned =>
            "No Bank Account credit will occur.",
        FinancialReconciliationOutcome.PlaceholderRemovedNoCollection =>
            "No collection or Bank Account movement will occur.",
        _ => "No executable financial effect is available."
    };
}
