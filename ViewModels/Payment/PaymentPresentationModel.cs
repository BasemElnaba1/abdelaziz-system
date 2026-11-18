using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.UI;

namespace HossamFullAuth.ViewModels.Payment;

/// <summary>
/// Read-only presentation rules for a financial obligation. These labels and
/// actions are deliberately not persisted as Payment states.
/// </summary>
public sealed record PaymentPresentationModel(
    FinancialStatusBadgeModel StatusBadge,
    string FilterStatus,
    bool CanRecordPayment,
    bool CanMarkPaymentBounced,
    bool CanViewReceipt,
    bool CanEditPayment,
    bool CanViewCheque)
{
    public static PaymentPresentationModel Create(
        State state,
        TypeOfPayment method,
        DateTime dueDate,
        DateTime asOfDate,
        bool hasMethodRecord,
        ChequeStatus? chequeStatus = null,
        bool hasReliableChequeWorkflow = false,
        bool? hasLinkedCheque = null,
        FinancialCollectionStatus? financialStatus = null)
    {
        var badge = financialStatus.HasValue
            ? FinancialUiPresentation.Payment(financialStatus.Value, dueDate, asOfDate, chequeStatus)
            : FinancialUiPresentation.Payment(
                state,
                method,
                dueDate,
                asOfDate,
                chequeStatus,
                hasReliableChequeWorkflow);

        return new PaymentPresentationModel(
            badge,
            FilterStatusFor(badge.Label),
            financialStatus == FinancialCollectionStatus.Outstanding
                && state == State.PendingPayment
                && !hasMethodRecord,
            method != TypeOfPayment.Cheque
                && state == State.PendingPayment
                && hasMethodRecord,
            financialStatus == FinancialCollectionStatus.Collected,
            method != TypeOfPayment.Cheque
                && hasMethodRecord
                && state != State.ClearPayment,
            method == TypeOfPayment.Cheque && (hasLinkedCheque ?? hasMethodRecord));
    }

    private static string FilterStatusFor(string label) => label switch
    {
        "Cheque Received" => "ChequeReceived",
        "Awaiting Bank Clearance" => "AwaitingBankClearance",
        "Returned" => "Returned",
        "Collected" => "Collected",
        "Overdue" => "Overdue",
        "Requires Review" => "ReviewRequired",
        _ => "Pending"
    };
}
