using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Dashboard;

namespace HossamFullAuth.ViewModels.FinancialReconciliation;

public enum ReconciliationProvenanceFilter
{
    HistoricalOrUnknown = 1,
    V2 = 2
}

public enum ReconciliationReviewGroup
{
    HistoricalReview = 1,
    CurrentWorkflowIntegrityReview = 2
}

public enum ReconciliationReasonCategory
{
    LegacyChequeStatusConflict,
    LegacyCollectionUnverified,
    MissingSettlementEvidence,
    PaymentChequeStateConflict,
    AmountMismatch,
    BankAccountConflict,
    MultipleFinancialOwners,
    ReturnedStateConflict,
    MethodRelationshipConflict,
    UnknownWorkflowProvenance,
    OtherIntegrityReview
}

public sealed class FinancialReconciliationQuery
{
    public string? Search { get; set; }
    public int? ProjectId { get; set; }
    public int? ContractId { get; set; }
    public int? TenantId { get; set; }
    public TypeOfPayment? PaymentMethod { get; set; }
    public State? PaymentState { get; set; }
    public ChequeStatus? ChequeStatus { get; set; }
    public ReconciliationProvenanceFilter? Provenance { get; set; }
    public string? ReasonCode { get; set; }
    public decimal? MinimumAmount { get; set; }
    public decimal? MaximumAmount { get; set; }
    public DateTime? DueFrom { get; set; }
    public DateTime? DueTo { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 100;
}

public sealed record ReconciliationFilterOption(int Id, string Label);
public sealed record ReconciliationReasonOption(string Code, string Label);

public sealed record FinancialReconciliationSummaryViewModel(
    int RecordsRequiringReview,
    decimal AmountRequiringReview,
    int HistoricalOrUnknownRecords,
    int V2InconsistentRecords,
    int ChequeRelatedReviews);

public sealed record FinancialReconciliationRowViewModel(
    int PaymentId,
    string PaymentReference,
    int ContractId,
    string ContractReference,
    string TenantName,
    string ProjectName,
    string UnitName,
    TypeOfPayment PaymentMethod,
    decimal Amount,
    DateTime DueDate,
    State PersistedPaymentState,
    string WorkflowGeneration,
    ReconciliationReviewGroup ReviewGroup,
    string ReviewGroupLabel,
    string EvaluatorStatus,
    string? ChequeNumber,
    ChequeStatus? ChequeStatus,
    string SettlementJournalState,
    FinancialReconciliationCaseLinkViewModel? Case,
    string ReasonCode,
    ReconciliationReasonCategory ReasonCategory,
    string ReviewReason,
    string RecommendedNextStep);

public sealed record FinancialReconciliationIndexViewModel(
    DashboardPageViewModel Navigation,
    FinancialReconciliationQuery Filters,
    FinancialReconciliationSummaryViewModel Summary,
    IReadOnlyList<FinancialReconciliationRowViewModel> Records,
    IReadOnlyList<ReconciliationFilterOption> Projects,
    IReadOnlyList<ReconciliationFilterOption> Contracts,
    IReadOnlyList<ReconciliationFilterOption> Tenants,
    IReadOnlyList<ReconciliationReasonOption> Reasons,
    int Page,
    int PageSize,
    int TotalRecords,
    int TotalPages)
{
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;
    public bool HasFilters => !string.IsNullOrWhiteSpace(Filters.Search)
                              || Filters.ProjectId.HasValue
                              || Filters.ContractId.HasValue
                              || Filters.TenantId.HasValue
                              || Filters.PaymentMethod.HasValue
                              || Filters.PaymentState.HasValue
                              || Filters.ChequeStatus.HasValue
                              || Filters.Provenance.HasValue
                              || !string.IsNullOrWhiteSpace(Filters.ReasonCode)
                              || Filters.MinimumAmount.HasValue
                              || Filters.MaximumAmount.HasValue
                              || Filters.DueFrom.HasValue
                              || Filters.DueTo.HasValue;
}

public sealed record ReconciliationChequeEvidenceViewModel(
    int Id,
    string ChequeNumber,
    string IssuingBank,
    decimal Amount,
    ChequeStatus Status,
    DateTime ReceivedDate,
    DateTime? SentToBankDate,
    DateTime? ClearanceDate,
    DateTime? ReturnedDate,
    string? ReturnReason,
    int? BatchId,
    string? BatchReference,
    string? DestinationBankAccount,
    bool AmountMatchesPayment,
    bool HasChequeCopy,
    bool HasCollectionDocument,
    bool HasBankStatement,
    bool HasBatchReceipt);

public sealed record ReconciliationSettlementJournalViewModel(
    int Id,
    int PaymentId,
    int ChequeId,
    int BankAccountId,
    string BankAccountName,
    decimal Amount,
    ChequeSettlementType SettlementType,
    DateTime SettlementDate,
    DateTime CreatedDate,
    string? CreatedByUser);

public sealed record ReconciliationBankAccountEvidenceViewModel(
    int Id,
    string Context,
    string AccountName,
    decimal CurrentBalance);

public sealed record ReconciliationOwnershipEvidenceViewModel(
    bool HasCheque,
    int PaymentReferences,
    int DepositReferences,
    int RefundReferences)
{
    public bool HasIntegrityWarning => HasCheque
                                       && (PaymentReferences != 1 || DepositReferences != 0 || RefundReferences != 0);
}

public sealed record FinancialReconciliationDetailsViewModel(
    DashboardPageViewModel Navigation,
    int PaymentId,
    string PaymentReference,
    int ContractId,
    string ContractReference,
    int TenantId,
    string TenantName,
    int ProjectId,
    string ProjectName,
    int UnitId,
    string UnitName,
    decimal Amount,
    DateTime DueDate,
    TypeOfPayment PaymentMethod,
    State PersistedPaymentState,
    string WorkflowGeneration,
    string EvaluatorStatus,
    string EvaluatorReasonCode,
    string EvaluatorReason,
    ReconciliationReasonCategory ReasonCategory,
    string BusinessExplanation,
    string RecommendedNextStep,
    ReconciliationReviewGroup ReviewGroup,
    string ReviewGroupLabel,
    DateTime? CollectionDate,
    bool HasWarning,
    ReconciliationChequeEvidenceViewModel? Cheque,
    IReadOnlyList<ReconciliationSettlementJournalViewModel> SettlementJournals,
    string SettlementEvidenceMessage,
    IReadOnlyList<ReconciliationBankAccountEvidenceViewModel> BankAccounts,
    bool HasBankAccountConflict,
    string BankAccountContextNotice,
    ReconciliationOwnershipEvidenceViewModel Ownership,
    FinancialReconciliationCaseLinkViewModel? Case)
{
    public bool CanCreateCase => Case == null || !Case.IsActive;
}
