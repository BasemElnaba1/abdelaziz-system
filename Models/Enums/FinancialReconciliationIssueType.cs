namespace HossamFullAuth.Models.Enums;

public enum FinancialReconciliationIssueType
{
    LegacyCollectionUnverified = 0,
    LegacyChequeStatusConflict = 1,
    LegacyPlaceholderCheque = 2,
    MissingSettlementEvidence = 3,
    PaymentChequeStateConflict = 4,
    BankAccountConflict = 5,
    AmountMismatch = 6,
    MultipleFinancialOwners = 7,
    ReturnedStateConflict = 8,
    MethodRelationshipConflict = 9,
    UnknownWorkflowProvenance = 10,
    Other = 11
}
