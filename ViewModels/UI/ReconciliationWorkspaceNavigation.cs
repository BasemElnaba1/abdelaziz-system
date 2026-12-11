namespace HossamFullAuth.ViewModels.UI;

public enum ReconciliationWorkspaceSection
{
    ReviewQueue,
    CaseHistory,
    IntegrityReview,
    CashBoxesAndTransfers
}

public sealed record ReconciliationWorkspaceTab(
    ReconciliationWorkspaceSection Section,
    string Label,
    string Controller,
    string Action);

public static class ReconciliationWorkspaceNavigation
{
    public static IReadOnlyList<ReconciliationWorkspaceTab> Tabs { get; } =
    [
        new(ReconciliationWorkspaceSection.ReviewQueue, "Review Queue", "FinancialReconciliation", "Index"),
        new(ReconciliationWorkspaceSection.CaseHistory, "Case History", "FinancialReconciliationCase", "History"),
        new(ReconciliationWorkspaceSection.IntegrityReview, "Integrity Review", "FinancialReconciliationIntegrity", "Index"),
        new(ReconciliationWorkspaceSection.CashBoxesAndTransfers, "Cash Boxes & Transfers", "AccountTransfer", "Index")
    ];

    public static ReconciliationWorkspaceSection? ActiveSection(string? controller, string? action = null)
    {
        if (string.Equals(controller, "FinancialReconciliation", StringComparison.OrdinalIgnoreCase))
            return ReconciliationWorkspaceSection.ReviewQueue;

        if (string.Equals(controller, "FinancialReconciliationCase", StringComparison.OrdinalIgnoreCase))
            return ReconciliationWorkspaceSection.CaseHistory;

        if (string.Equals(controller, "FinancialReconciliationIntegrity", StringComparison.OrdinalIgnoreCase))
            return ReconciliationWorkspaceSection.IntegrityReview;

        if (string.Equals(controller, "AccountTransfer", StringComparison.OrdinalIgnoreCase))
            return ReconciliationWorkspaceSection.CashBoxesAndTransfers;

        return null;
    }

    public static bool IsWorkspaceController(string? controller) =>
        ActiveSection(controller).HasValue;
}
