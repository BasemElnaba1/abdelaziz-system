using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.FinancialReconciliation;

namespace HossamFullAuth.ViewModels.UI;

/// <summary>Business-friendly labels for the read-only reconciliation queue filters.</summary>
public static class ReconciliationFilterPresentation
{
    public const string SearchLabel = "Search";
    public const string ProjectLabel = "Project";
    public const string ContractLabel = "Contract";
    public const string TenantLabel = "Tenant";
    public const string PaymentMethodLabel = "Payment Method";
    public const string DueFromLabel = "Due Date From";
    public const string DueToLabel = "Due Date To";

    public const string PaymentStateLabel = "Recorded Payment State";
    public const string ChequeStatusLabel = "Cheque Status";
    public const string PaymentOriginLabel = "Payment Origin";
    public const string ReviewReasonLabel = "Review Reason";
    public const string MinimumAmountLabel = "Amount From";
    public const string MaximumAmountLabel = "Amount To";

    public const string ResetAction = "Index";

    public static IReadOnlyList<string> CommonFilterLabels { get; } =
    [
        SearchLabel,
        ProjectLabel,
        ContractLabel,
        TenantLabel,
        PaymentMethodLabel,
        DueFromLabel,
        DueToLabel
    ];

    public static IReadOnlyList<string> AdvancedFilterLabels { get; } =
    [
        PaymentStateLabel,
        ChequeStatusLabel,
        PaymentOriginLabel,
        ReviewReasonLabel,
        MinimumAmountLabel,
        MaximumAmountLabel
    ];

    public static bool HasAdvancedFilters(FinancialReconciliationQuery query) =>
        query.PaymentState.HasValue
        || query.ChequeStatus.HasValue
        || query.Provenance.HasValue
        || !string.IsNullOrWhiteSpace(query.ReasonCode)
        || query.MinimumAmount.HasValue
        || query.MaximumAmount.HasValue;

    public static string PaymentState(State state) => state switch
    {
        State.ClearPayment => "Collected",
        State.PendingPayment => "Pending",
        State.BouncePayment => "Returned",
        State.CasePayment => "Requires Review",
        _ => state.ToString()
    };

    public static string PaymentOrigin(ReconciliationProvenanceFilter provenance) => provenance switch
    {
        ReconciliationProvenanceFilter.V2 => "Current Workflow (V2)",
        ReconciliationProvenanceFilter.HistoricalOrUnknown => "Historical / Legacy",
        _ => provenance.ToString()
    };

    public static string ReviewCategory(ReconciliationReasonCategory category) => category switch
    {
        ReconciliationReasonCategory.LegacyChequeStatusConflict => "Legacy Cheque Status Conflict",
        ReconciliationReasonCategory.LegacyCollectionUnverified => "Historical Collection Unverified",
        ReconciliationReasonCategory.MissingSettlementEvidence => "Missing Settlement Evidence",
        ReconciliationReasonCategory.PaymentChequeStateConflict => "Payment / Cheque State Conflict",
        ReconciliationReasonCategory.AmountMismatch => "Amount Mismatch",
        ReconciliationReasonCategory.BankAccountConflict => "Bank Account Conflict",
        ReconciliationReasonCategory.MultipleFinancialOwners => "Multiple Financial Owners",
        ReconciliationReasonCategory.ReturnedStateConflict => "Returned State Conflict",
        ReconciliationReasonCategory.MethodRelationshipConflict => "Payment Method Relationship Conflict",
        ReconciliationReasonCategory.UnknownWorkflowProvenance => "Unknown Payment Origin",
        ReconciliationReasonCategory.OtherIntegrityReview => "Other Integrity Review",
        _ => category.ToString()
    };

    public static IReadOnlyList<string> ActiveFilters(FinancialReconciliationIndexViewModel model)
    {
        var query = model.Filters;
        var active = new List<string>();

        Add(active, SearchLabel, string.IsNullOrWhiteSpace(query.Search) ? null : $"“{query.Search.Trim()}”");
        Add(active, ProjectLabel, FindLabel(model.Projects, query.ProjectId));
        Add(active, ContractLabel, FindLabel(model.Contracts, query.ContractId));
        Add(active, TenantLabel, FindLabel(model.Tenants, query.TenantId));
        Add(active, PaymentMethodLabel, query.PaymentMethod.HasValue ? FinancialUiPresentation.PaymentMethod(query.PaymentMethod.Value) : null);
        Add(active, DueFromLabel, query.DueFrom?.ToString("dd MMM yyyy"));
        Add(active, DueToLabel, query.DueTo?.ToString("dd MMM yyyy"));
        Add(active, PaymentStateLabel, query.PaymentState.HasValue ? PaymentState(query.PaymentState.Value) : null);
        Add(active, ChequeStatusLabel, query.ChequeStatus.HasValue ? FinancialUiPresentation.ChequeLabel(query.ChequeStatus.Value) : null);
        Add(active, PaymentOriginLabel, query.Provenance.HasValue ? PaymentOrigin(query.Provenance.Value) : null);
        Add(active, ReviewReasonLabel, model.Reasons.FirstOrDefault(item => item.Code == query.ReasonCode)?.Label);
        Add(active, MinimumAmountLabel, query.MinimumAmount.HasValue ? FinancialUiPresentation.Aed(query.MinimumAmount.Value) : null);
        Add(active, MaximumAmountLabel, query.MaximumAmount.HasValue ? FinancialUiPresentation.Aed(query.MaximumAmount.Value) : null);

        return active;
    }

    private static string? FindLabel(IReadOnlyList<ReconciliationFilterOption> options, int? id) =>
        id.HasValue ? options.FirstOrDefault(item => item.Id == id.Value)?.Label ?? $"#{id.Value}" : null;

    private static void Add(ICollection<string> filters, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            filters.Add($"{label}: {value}");
    }
}
