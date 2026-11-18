namespace HossamFullAuth.Models.Enums;

public enum FinancialReconciliationDecision
{
    NoDecision = 0,
    ConfirmHistoricalClearanceAlreadyPosted = 1,
    ConfirmClearanceRequiresPosting = 2,
    ConfirmChequeReturned = 3,
    ConfirmNoPhysicalChequeExists = 4,
    ConfirmCurrentStateIsCorrect = 5,
    RequiresFurtherEvidence = 6,
    RejectReconciliation = 7
}
