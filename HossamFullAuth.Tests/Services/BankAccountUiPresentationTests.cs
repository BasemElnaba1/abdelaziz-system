using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.UI;

namespace HossamFullAuth.Tests.Services;

public sealed class BankAccountUiPresentationTests
{
    [Fact]
    public void Currency_UsesExplicitAedFormatting()
    {
        Assert.Equal("AED 10,000.00", FinancialUiPresentation.Aed(10_000m));
    }

    [Fact]
    public void Variance_IsFormattedAsAed()
    {
        var variance = FinancialUiPresentation.Variance(10_000m, 9_000m);

        Assert.Equal("AED 1,000.00", FinancialUiPresentation.Aed(variance!.Value));
    }

    [Theory]
    [InlineData(BankAccountLedgerIntegrityStatus.Healthy, "Healthy")]
    [InlineData(BankAccountLedgerIntegrityStatus.ReviewRequired, "Requires Review")]
    [InlineData(BankAccountLedgerIntegrityStatus.CriticalConflict, "Critical Conflict")]
    public void LedgerIntegrity_UsesFriendlyLabel(
        BankAccountLedgerIntegrityStatus status,
        string expected)
    {
        var label = FinancialUiPresentation.LedgerIntegrity(status).Label;

        Assert.Equal(expected, label);
        Assert.DoesNotContain("ReviewRequired", label);
        Assert.DoesNotContain("CriticalConflict", label);
    }

    [Theory]
    [InlineData(BankAccountTransactionDirection.Credit, "Credit")]
    [InlineData(BankAccountTransactionDirection.Debit, "Debit")]
    public void Direction_UsesReadableLabel(
        BankAccountTransactionDirection direction,
        string expected)
    {
        Assert.Equal(expected, FinancialUiPresentation.TransactionDirection(direction).Label);
    }

    [Theory]
    [InlineData(BankAccountTransactionType.OpeningBalance, "Opening Balance")]
    [InlineData(BankAccountTransactionType.CashPaymentReceipt, "Cash Payment Receipt")]
    [InlineData(BankAccountTransactionType.TransferPaymentReceipt, "Bank Transfer Receipt")]
    [InlineData(BankAccountTransactionType.ChequeClearance, "Cheque Clearance")]
    [InlineData(BankAccountTransactionType.ReconciliationChequePosting, "Reconciliation Cheque Posting")]
    [InlineData(BankAccountTransactionType.ExpensePayment, "Expense Payment")]
    [InlineData(BankAccountTransactionType.ExpenseReversal, "Expense Reversal")]
    [InlineData(BankAccountTransactionType.SalaryPayment, "Salary Payment")]
    [InlineData(BankAccountTransactionType.InstallmentPayment, "Installment Payment")]
    [InlineData(BankAccountTransactionType.InstallmentTransferDebit, "Installment Transfer Debit")]
    [InlineData(BankAccountTransactionType.InstallmentTransferCredit, "Installment Transfer Credit")]
    public void TransactionType_UsesFriendlyLabel(
        BankAccountTransactionType type,
        string expected)
    {
        Assert.Equal(expected, FinancialUiPresentation.TransactionType(type));
    }

    [Fact]
    public void AuthoritativeLedgerWording_IsExplicit()
    {
        Assert.Equal(
            "Bank Account Transactions are the authoritative account-movement record.",
            FinancialUiPresentation.AuthoritativeLedgerDescription);
    }
}
