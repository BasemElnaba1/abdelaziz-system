namespace HossamFullAuth.Models.Enums;

public enum FinancialReconciliationIntegrityReasonCode
{
    None = 0,
    CaseMissing,
    CaseStatusMismatch,
    DecisionMismatch,
    ExecutionSnapshotMismatch,
    PaymentMissing,
    PaymentStateMismatch,
    ChequeStateMismatch,
    WorkflowProvenanceMismatch,
    AmountMismatch,
    SettlementJournalMissing,
    SettlementJournalUnexpected,
    SettlementJournalMismatch,
    BankAccountMismatch,
    SettlementDateMismatch,
    ReturnEvidenceMismatch,
    ExecutionDuplicate,
    EvidenceMissing,
    EvaluatorMismatch,
    OriginalChequeMissing,
    RelationshipMismatch,
    UnknownConflict,
    BankAccountLedgerMissing = 27,
    BankAccountLedgerUnexpected = 28,
    BankAccountLedgerMismatch = 29
}
