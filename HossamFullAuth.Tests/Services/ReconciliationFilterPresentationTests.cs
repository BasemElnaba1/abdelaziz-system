using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using HossamFullAuth.ViewModels.UI;

namespace HossamFullAuth.Tests.Services;

public sealed class ReconciliationFilterPresentationTests
{
    [Fact]
    public void CommonFilters_UseBusinessLabelsInExpectedOrder()
    {
        Assert.Equal(
            ["Search", "Project", "Contract", "Tenant", "Payment Method", "Due Date From", "Due Date To"],
            ReconciliationFilterPresentation.CommonFilterLabels);
    }

    [Fact]
    public void AdvancedFilters_KeepEveryDiagnosticFilterGrouped()
    {
        Assert.Equal(
            ["Recorded Payment State", "Cheque Status", "Payment Origin", "Review Reason", "Amount From", "Amount To"],
            ReconciliationFilterPresentation.AdvancedFilterLabels);
    }

    [Fact]
    public void AdvancedFilters_AreClosedForDefaultQuery()
    {
        Assert.False(ReconciliationFilterPresentation.HasAdvancedFilters(new FinancialReconciliationQuery()));
    }

    [Fact]
    public void AdvancedFilters_AreOpenWhenAnyAdvancedValueIsActive()
    {
        FinancialReconciliationQuery[] queries =
        [
            new() { PaymentState = State.PendingPayment },
            new() { ChequeStatus = ChequeStatus.SentToBank },
            new() { Provenance = ReconciliationProvenanceFilter.V2 },
            new() { ReasonCode = "MissingSettlementEvidence" },
            new() { MinimumAmount = 100m },
            new() { MaximumAmount = 500m }
        ];

        Assert.All(queries, query => Assert.True(ReconciliationFilterPresentation.HasAdvancedFilters(query)));
    }

    [Theory]
    [InlineData(ReconciliationProvenanceFilter.V2, "Current Workflow (V2)", "V2")]
    [InlineData(ReconciliationProvenanceFilter.HistoricalOrUnknown, "Historical / Legacy", "HistoricalOrUnknown")]
    public void PaymentOrigin_UsesFriendlyLabelWithoutChangingSubmittedValue(
        ReconciliationProvenanceFilter value,
        string expectedLabel,
        string expectedSubmittedValue)
    {
        Assert.Equal(expectedLabel, ReconciliationFilterPresentation.PaymentOrigin(value));
        Assert.Equal(expectedSubmittedValue, value.ToString());
    }

    [Theory]
    [InlineData(State.ClearPayment, "Collected", "ClearPayment")]
    [InlineData(State.PendingPayment, "Pending", "PendingPayment")]
    [InlineData(State.BouncePayment, "Returned", "BouncePayment")]
    [InlineData(State.CasePayment, "Requires Review", "CasePayment")]
    public void PaymentState_UsesFriendlyLabelWithoutChangingSubmittedValue(
        State value,
        string expectedLabel,
        string expectedSubmittedValue)
    {
        Assert.Equal(expectedLabel, ReconciliationFilterPresentation.PaymentState(value));
        Assert.Equal(expectedSubmittedValue, value.ToString());
    }

    [Fact]
    public void ResetFilters_ReturnsToUnfilteredReviewQueue()
    {
        Assert.Equal("Index", ReconciliationFilterPresentation.ResetAction);
    }

    [Theory]
    [InlineData(ReconciliationReasonCategory.PaymentChequeStateConflict, "Payment / Cheque State Conflict")]
    [InlineData(ReconciliationReasonCategory.UnknownWorkflowProvenance, "Unknown Payment Origin")]
    [InlineData(ReconciliationReasonCategory.OtherIntegrityReview, "Other Integrity Review")]
    public void ReviewCategory_DoesNotExposeRawEnumName(
        ReconciliationReasonCategory category,
        string expected)
    {
        Assert.Equal(expected, ReconciliationFilterPresentation.ReviewCategory(category));
        Assert.NotEqual(category.ToString(), expected);
    }

    [Fact]
    public void ExistingQueryParameterNames_AreUnchanged()
    {
        var propertyNames = typeof(FinancialReconciliationQuery)
            .GetProperties()
            .Select(property => property.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(
            new HashSet<string>(StringComparer.Ordinal)
            {
                "Search", "ProjectId", "ContractId", "TenantId", "PaymentMethod", "PaymentState",
                "ChequeStatus", "Provenance", "ReasonCode", "MinimumAmount", "MaximumAmount",
                "DueFrom", "DueTo", "Page", "PageSize"
            },
            propertyNames);
    }
}
