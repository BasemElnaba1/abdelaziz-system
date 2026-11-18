using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using HossamFullAuth.ViewModels.UI;

namespace HossamFullAuth.Tests.Services;

public sealed class ReconciliationQueuePresentationTests
{
    [Theory]
    [InlineData(ReconciliationReviewGroup.HistoricalReview, "Historical Review")]
    [InlineData(ReconciliationReviewGroup.CurrentWorkflowIntegrityReview, "Current Workflow Integrity Review")]
    public void ReviewGroup_UsesBusinessLabel(ReconciliationReviewGroup group, string expected)
    {
        Assert.Equal(expected, ReconciliationQueuePresentation.ReviewGroup(group));
    }

    [Theory]
    [InlineData(ReconciliationReasonCategory.PaymentChequeStateConflict, "Payment / Cheque State Conflict")]
    [InlineData(ReconciliationReasonCategory.UnknownWorkflowProvenance, "Unknown Payment Origin")]
    public void ReviewIssueTitle_IsFriendlyAndNotTheRawReasonCode(
        ReconciliationReasonCategory category,
        string expected)
    {
        var label = ReconciliationQueuePresentation.ReviewIssueTitle(category);

        Assert.Equal(expected, label);
        Assert.NotEqual(category.ToString(), label);
    }

    [Fact]
    public void MissingCase_UsesFriendlyNeutralStatus()
    {
        var badge = ReconciliationQueuePresentation.CaseStatus(null);

        Assert.Equal("No Case", badge.Label);
        Assert.Equal(FinancialStatusTone.Neutral, badge.Tone);
    }

    [Theory]
    [InlineData(FinancialReconciliationCaseStatus.Draft, "Draft")]
    [InlineData(FinancialReconciliationCaseStatus.PendingApproval, "Pending Approval")]
    [InlineData(FinancialReconciliationCaseStatus.Approved, "Approved — Awaiting Execution")]
    [InlineData(FinancialReconciliationCaseStatus.Executed, "Executed")]
    [InlineData(FinancialReconciliationCaseStatus.Rejected, "Rejected")]
    [InlineData(FinancialReconciliationCaseStatus.Cancelled, "Cancelled")]
    public void ExistingCase_UsesSharedFriendlyStatus(
        FinancialReconciliationCaseStatus status,
        string expected)
    {
        var badge = ReconciliationQueuePresentation.CaseStatus(Case(status, isActive: true));

        Assert.Equal(expected, badge.Label);
    }

    [Fact]
    public void CaseCreationEligibility_MatchesExistingDetailsRule()
    {
        Assert.True(ReconciliationQueuePresentation.CanCreateCase(null));
        Assert.False(ReconciliationQueuePresentation.CanCreateCase(
            Case(FinancialReconciliationCaseStatus.PendingApproval, isActive: true)));
        Assert.True(ReconciliationQueuePresentation.CanCreateCase(
            Case(FinancialReconciliationCaseStatus.Executed, isActive: false)));
    }

    [Fact]
    public void QueueUsesExistingSharedFinancialLabels()
    {
        Assert.Equal("AED 12,345.67", FinancialUiPresentation.Aed(12_345.67m));
        Assert.Equal("Bank Transfer", FinancialUiPresentation.PaymentMethod(TypeOfPayment.BankTransfer));
        Assert.Equal("Awaiting Bank Clearance", FinancialUiPresentation.Cheque(ChequeStatus.SentToBank).Label);
    }

    private static FinancialReconciliationCaseLinkViewModel Case(
        FinancialReconciliationCaseStatus status,
        bool isActive) => new(
        42,
        status,
        FinancialReconciliationDecision.NoDecision,
        isActive);
}
