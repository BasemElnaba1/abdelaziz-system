using HossamFullAuth.ViewModels.UI;

namespace HossamFullAuth.Tests.Services;

public sealed class ReconciliationWorkspaceNavigationTests
{
    [Theory]
    [InlineData("FinancialReconciliation", "Index", ReconciliationWorkspaceSection.ReviewQueue)]
    [InlineData("FinancialReconciliation", "Details", ReconciliationWorkspaceSection.ReviewQueue)]
    [InlineData("FinancialReconciliationCase", "History", ReconciliationWorkspaceSection.CaseHistory)]
    [InlineData("FinancialReconciliationCase", "Details", ReconciliationWorkspaceSection.CaseHistory)]
    [InlineData("FinancialReconciliationCase", "ReviewExecution", ReconciliationWorkspaceSection.CaseHistory)]
    [InlineData("FinancialReconciliationIntegrity", "Index", ReconciliationWorkspaceSection.IntegrityReview)]
    [InlineData("FinancialReconciliationIntegrity", "Details", ReconciliationWorkspaceSection.IntegrityReview)]
    public void ActiveSection_MapsEveryWorkspacePage(
        string controller,
        string action,
        ReconciliationWorkspaceSection expected)
    {
        Assert.Equal(expected, ReconciliationWorkspaceNavigation.ActiveSection(controller, action));
    }

    [Fact]
    public void Tabs_UseVerifiedBusinessRoutesAndLabels()
    {
        Assert.Collection(
            ReconciliationWorkspaceNavigation.Tabs,
            tab => Assert.Equal(("Review Queue", "FinancialReconciliation", "Index"), (tab.Label, tab.Controller, tab.Action)),
            tab => Assert.Equal(("Case History", "FinancialReconciliationCase", "History"), (tab.Label, tab.Controller, tab.Action)),
            tab => Assert.Equal(("Integrity Review", "FinancialReconciliationIntegrity", "Index"), (tab.Label, tab.Controller, tab.Action)));
    }

    [Theory]
    [InlineData("FinancialReconciliation")]
    [InlineData("financialreconciliationcase")]
    [InlineData("FINANCIALRECONCILIATIONINTEGRITY")]
    public void MainFinancialNavigation_IsActiveAcrossWorkspaceControllers(string controller)
    {
        Assert.True(ReconciliationWorkspaceNavigation.IsWorkspaceController(controller));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Dashboard")]
    [InlineData("Payment")]
    public void UnrelatedControllers_DoNotActivateFinancialReconciliation(string? controller)
    {
        Assert.False(ReconciliationWorkspaceNavigation.IsWorkspaceController(controller));
        Assert.Null(ReconciliationWorkspaceNavigation.ActiveSection(controller));
    }
}
