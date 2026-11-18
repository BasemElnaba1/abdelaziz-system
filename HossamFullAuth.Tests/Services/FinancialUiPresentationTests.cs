using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.UI;

namespace HossamFullAuth.Tests.Services;

public sealed class FinancialUiPresentationTests
{
    private static readonly DateTime DueDate = new(2026, 9, 1);
    private static readonly DateTime AsOf = new(2026, 8, 25);

    [Theory]
    [InlineData(FinancialCollectionStatus.Collected, null, "Collected")]
    [InlineData(FinancialCollectionStatus.AwaitingChequeClearance, ChequeStatus.SentToBank, "Awaiting Bank Clearance")]
    [InlineData(FinancialCollectionStatus.Returned, ChequeStatus.Returned, "Returned")]
    [InlineData(FinancialCollectionStatus.ReviewRequired, null, "Requires Review")]
    public void PaymentStatus_UsesCanonicalLabel(
        FinancialCollectionStatus status,
        ChequeStatus? chequeStatus,
        string expected)
    {
        Assert.Equal(expected, FinancialUiPresentation.Payment(status, DueDate, AsOf, chequeStatus).Label);
    }

    [Theory]
    [InlineData(ChequeStatus.Withdrawn, "Cleared")]
    [InlineData(ChequeStatus.SentToBank, "Awaiting Bank Clearance")]
    [InlineData(ChequeStatus.Received, "Cheque Received")]
    public void ChequeStatus_UsesCanonicalLabel(ChequeStatus status, string expected)
    {
        Assert.Equal(expected, FinancialUiPresentation.Cheque(status).Label);
    }

    [Fact]
    public void PaymentMethod_BankTransfer_IsFriendly()
    {
        Assert.Equal("Bank Transfer", FinancialUiPresentation.PaymentMethod(TypeOfPayment.BankTransfer));
    }

    [Theory]
    [InlineData(PaymentType.RentPayment, "Rent Payment")]
    [InlineData(PaymentType.VatPayment, "VAT Payment")]
    public void PaymentType_UsesFriendlyLabel(PaymentType type, string expected)
    {
        Assert.Equal(expected, FinancialUiPresentation.PaymentType(type));
    }

    [Fact]
    public void BankBatch_PartiallyProcessed_IsFriendly()
    {
        Assert.Equal(
            "Partially Processed",
            FinancialUiPresentation.BankBatch(ChequeBankBatchStatus.PartiallyProcessed).Label);
    }

    [Fact]
    public void ApprovedCase_IsAwaitingExecution_AndDistinctFromExecuted()
    {
        var approved = FinancialUiPresentation.ReconciliationCase(FinancialReconciliationCaseStatus.Approved);
        var executed = FinancialUiPresentation.ReconciliationCase(FinancialReconciliationCaseStatus.Executed);

        Assert.Equal("Approved — Awaiting Execution", approved.Label);
        Assert.Equal("Executed", executed.Label);
        Assert.Equal(FinancialStatusTone.Warning, approved.Tone);
        Assert.Equal(FinancialStatusTone.Success, executed.Tone);
        Assert.NotEqual(approved.Classes, executed.Classes);
    }

    [Theory]
    [InlineData(FinancialReconciliationIntegrityStatus.Healthy, "Healthy", FinancialStatusTone.Success)]
    [InlineData(FinancialReconciliationIntegrityStatus.ReviewRequired, "Requires Review", FinancialStatusTone.Warning)]
    [InlineData(FinancialReconciliationIntegrityStatus.CriticalConflict, "Critical Conflict", FinancialStatusTone.Danger)]
    public void ReconciliationIntegrity_UsesCanonicalPresentation(
        FinancialReconciliationIntegrityStatus status,
        string label,
        FinancialStatusTone tone)
    {
        var badge = FinancialUiPresentation.Integrity(status);

        Assert.Equal(label, badge.Label);
        Assert.Equal(tone, badge.Tone);
    }

    [Fact]
    public void PersistedEnumValues_AreUnchanged()
    {
        Assert.Equal(0, (int)ChequeStatus.Received);
        Assert.Equal(1, (int)ChequeStatus.SentToBank);
        Assert.Equal(2, (int)ChequeStatus.Withdrawn);
        Assert.Equal(3, (int)ChequeStatus.Returned);
        Assert.Equal(1, (int)FinancialReconciliationCaseStatus.PendingApproval);
        Assert.Equal(2, (int)FinancialReconciliationCaseStatus.Approved);
        Assert.Equal(5, (int)FinancialReconciliationCaseStatus.Executed);
    }
}
