using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.UI;

namespace HossamFullAuth.Tests.Services;

public sealed class ReconciliationCasePresentationTests
{
    [Theory]
    [InlineData("V2", "Current Workflow Integrity Review")]
    [InlineData("Legacy / Unknown", "Historical Review")]
    public void ReviewGroup_UsesFriendlyLabel(string workflow, string expected)
    {
        Assert.Equal(expected, ReconciliationCasePresentation.ReviewGroup(workflow));
    }

    [Fact]
    public void Issue_UsesFriendlyReasonInsteadOfRawEnum()
    {
        var label = ReconciliationCasePresentation.Issue(
            FinancialReconciliationIssueType.PaymentChequeStateConflict);

        Assert.Equal("Payment / Cheque State Conflict", label);
        Assert.NotEqual(FinancialReconciliationIssueType.PaymentChequeStateConflict.ToString(), label);
    }

    [Fact]
    public void ApprovedCase_UsesAwaitingExecutionLabel()
    {
        Assert.Equal(
            "Approved — Awaiting Execution",
            FinancialUiPresentation.ReconciliationCase(FinancialReconciliationCaseStatus.Approved).Label);
    }

    [Theory]
    [InlineData(FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted, "Historical Collection Confirmed — Already Posted", "No second bank posting occurred")]
    [InlineData(FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation, "Collection Posted During Reconciliation", "posted to the approved Bank Account")]
    [InlineData(FinancialReconciliationOutcome.ConfirmedReturned, "Cheque Return Confirmed", "No bank credit occurred")]
    [InlineData(FinancialReconciliationOutcome.PlaceholderRemovedNoCollection, "Placeholder Removed — No Collection", "No collection was recorded")]
    public void ExecutionOutcome_UsesFriendlyLabelAndExplicitFinancialEffect(
        FinancialReconciliationOutcome outcome,
        string expectedLabel,
        string expectedExplanation)
    {
        var label = ReconciliationCasePresentation.ExecutionOutcome(outcome);
        var explanation = ReconciliationCasePresentation.ExecutionExplanation(outcome);

        Assert.Equal(expectedLabel, label);
        Assert.Contains(expectedExplanation, explanation);
        Assert.NotEqual(outcome.ToString(), label);
    }

    [Theory]
    [InlineData(FinancialReconciliationDecision.ConfirmHistoricalClearanceAlreadyPosted, "Confirm Historical Clearance — Already Posted")]
    [InlineData(FinancialReconciliationDecision.ConfirmClearanceRequiresPosting, "Confirm Clearance — Posting Required")]
    [InlineData(FinancialReconciliationDecision.ConfirmChequeReturned, "Confirm Cheque Returned")]
    public void Decision_UsesFriendlyLabel(FinancialReconciliationDecision decision, string expected)
    {
        Assert.Equal(expected, ReconciliationCasePresentation.Decision(decision));
    }

    [Fact]
    public void SharedAedFormatting_IsUsedForCaseAmounts()
    {
        Assert.Equal("AED 12,345.67", FinancialUiPresentation.Aed(12_345.67m));
    }

    [Theory]
    [InlineData(FinancialReconciliationOutcome.HistoricalCollectedAlreadyPosted, "Historical Collection Confirmed", "No new Bank Account posting will occur.")]
    [InlineData(FinancialReconciliationOutcome.CollectedAndPostedDuringReconciliation, "Collection Confirmed and Posted", "Execution will credit the approved Bank Account.")]
    [InlineData(FinancialReconciliationOutcome.ConfirmedReturned, "Returned Cheque Confirmed", "No Bank Account credit will occur.")]
    [InlineData(FinancialReconciliationOutcome.PlaceholderRemovedNoCollection, "Legacy Placeholder Removed", "No collection or Bank Account movement will occur.")]
    public void ExecutionReview_ExplainsOutcomeAndFinancialEffect(
        FinancialReconciliationOutcome outcome,
        string expectedLabel,
        string expectedEffect)
    {
        Assert.Equal(expectedLabel, ReconciliationCasePresentation.ExecutionReviewOutcome(outcome));
        Assert.Equal(expectedEffect, ReconciliationCasePresentation.ExecutionReviewEffect(outcome));
        Assert.NotEqual(outcome.ToString(), expectedLabel);
    }
}
