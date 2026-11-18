using HossamFullAuth.ViewModels.FinancialReconciliation;

namespace HossamFullAuth.ViewModels.UI;

/// <summary>Read-only presentation helpers for the reconciliation review queue.</summary>
public static class ReconciliationQueuePresentation
{
    public static string ReviewGroup(ReconciliationReviewGroup group) => group switch
    {
        ReconciliationReviewGroup.HistoricalReview => "Historical Review",
        ReconciliationReviewGroup.CurrentWorkflowIntegrityReview => "Current Workflow Integrity Review",
        _ => group.ToString()
    };

    public static string ReviewIssueTitle(ReconciliationReasonCategory category) =>
        ReconciliationFilterPresentation.ReviewCategory(category);

    public static FinancialStatusBadgeModel CaseStatus(FinancialReconciliationCaseLinkViewModel? reconciliationCase) =>
        reconciliationCase == null
            ? new FinancialStatusBadgeModel("No Case", FinancialStatusTone.Neutral)
            : FinancialUiPresentation.ReconciliationCase(reconciliationCase.Status);

    public static bool CanCreateCase(FinancialReconciliationCaseLinkViewModel? reconciliationCase) =>
        reconciliationCase == null || !reconciliationCase.IsActive;
}
