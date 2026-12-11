using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Payment;

namespace HossamFullAuth.Services.Payment;

public sealed record PaymentMethodMutabilityResult(
    bool CanSwitchMethod,
    bool IsHardLocked,
    bool RequiresChequeCancellation,
    string? Reason = null);

public static class PaymentMethodMutabilityGuard
{
    public const string SettledLockedMessage =
        "Settled — payment method is locked because funds have already been collected.";

    public const string SentToBankBlockedMessage =
        "This cheque has already been sent to the bank. Mark it as Returned or Withdrawn first before changing the payment method.";

    public const string PartiallyPaidMessage =
        "This installment is partially paid. Use Collections to record the remaining unpaid balance with any payment method.";

    public static PaymentMethodMutabilityResult Evaluate(
        Models.Entities.Payment payment,
        FinancialCollectionStatus? collectionStatus = null,
        decimal? installmentPaidAmount = null,
        bool hasClearedChequeSettlements = false)
    {
        if (payment.IsDeleted)
            return new(false, true, false, "This payment record has been deleted.");

        if (payment.State == State.FrozenLegal)
            return new(false, true, false, "Frozen under Legal Action — manage from the Legal Cases Report.");

        if (payment.State == State.BadDebt)
            return new(false, true, false, "Archived as Uncollectible / Bad Debt.");

        if (payment.State == State.Voided)
            return new(false, true, false, "Voided due to Early Termination.");

        if (payment.Chqeue != null && !payment.Chqeue.IsDeleted && payment.Chqeue.Status == ChequeStatus.HeldForLegal)
            return new(false, true, false, "Cheque is held for legal proceedings.");

        if (payment.State == State.CasePayment)
            return new(false, true, false, "Payment is in a legal case state and cannot change payment method.");

        // Hard-locked: Paid / Collected / Cash on Hand / Cleared
        if (collectionStatus == FinancialCollectionStatus.Collected
            || payment.State == State.ClearPayment
            || payment.CashId.HasValue
            || payment.TransferId.HasValue
            || payment.Cash != null
            || payment.Transfer != null
            || (payment.Chqeue != null && !payment.Chqeue.IsDeleted
                && payment.Chqeue.Status is ChequeStatus.Withdrawn or ChequeStatus.Settled))
        {
            return new(false, true, false, SettledLockedMessage);
        }

        // Partially paid via ScheduledInstallment: lock settled portion
        if (installmentPaidAmount.HasValue && installmentPaidAmount.Value > 0m)
        {
            if (installmentPaidAmount.Value >= payment.Amount)
                return new(false, true, false, SettledLockedMessage);

            return new(false, false, false, PartiallyPaidMessage);
        }

        if (hasClearedChequeSettlements)
            return new(false, true, false, "This returned cheque already has cleared partial settlement payments. Use Cheque Settlement to finish collecting the remaining balance.");

        // Unrecorded Pending / Overdue installment — freely mutable
        if (payment.State == State.PendingPayment && !payment.ChqeueId.HasValue && payment.Chqeue == null)
            return new(true, false, false);

        // Linked Cheque handling
        if (payment.Chqeue != null && !payment.Chqeue.IsDeleted)
        {
            // SentToBank — must be marked Returned or Withdrawn first
            if (payment.Chqeue.Status == ChequeStatus.SentToBank
                || (payment.Chqeue.Status == ChequeStatus.Received && payment.Chqeue.ChequeBankBatchId.HasValue))
            {
                return new(false, false, false, SentToBankBlockedMessage);
            }

            // Received (in-hand, not yet sent to bank) or Returned/Bounced — allowed with audit cancellation
            if (payment.Chqeue.Status == ChequeStatus.Received && !payment.Chqeue.ChequeBankBatchId.HasValue)
                return new(true, false, true);

            if (payment.Chqeue.Status == ChequeStatus.Returned && payment.State == State.BouncePayment)
                return new(true, false, true);
        }

        if (payment.State == State.BouncePayment && !payment.ChqeueId.HasValue && payment.Chqeue == null)
            return new(true, false, false);

        return new(false, true, false, "Payment method cannot be changed in its current state.");
    }

    public static PaymentMethodMutabilityResult Evaluate(ViewPaymentViewModel payment)
    {
        if (payment.State == State.FrozenLegal)
            return new(false, true, false, "Frozen under Legal Action — manage from the Legal Cases Report.");

        if (payment.State == State.BadDebt)
            return new(false, true, false, "Archived as Uncollectible / Bad Debt.");

        if (payment.State == State.Voided)
            return new(false, true, false, "Voided due to Early Termination.");

        if (payment.Chqeue != null && payment.Chqeue.Status == ChequeStatus.HeldForLegal)
            return new(false, true, false, "Cheque is held for legal proceedings.");

        if (payment.State == State.CasePayment)
            return new(false, true, false, "Payment is in a legal case state and cannot change payment method.");

        if (payment.FinancialCollectionStatus == FinancialCollectionStatus.Collected
            || payment.State == State.ClearPayment
            || payment.CashId.HasValue
            || payment.TransferId.HasValue
            || payment.Cash != null
            || payment.Transfer != null
            || (payment.Chqeue != null && payment.Chqeue.Status is ChequeStatus.Withdrawn or ChequeStatus.Settled))
        {
            return new(false, true, false, SettledLockedMessage);
        }

        if (payment.State == State.PendingPayment && !payment.ChqeueId.HasValue && payment.Chqeue == null)
            return new(true, false, false);

        if (payment.Chqeue != null)
        {
            if (payment.Chqeue.Status == ChequeStatus.SentToBank
                || (payment.Chqeue.Status == ChequeStatus.Received && payment.Chqeue.ChequeBankBatchId.HasValue))
            {
                return new(false, false, false, SentToBankBlockedMessage);
            }

            if ((payment.Chqeue.Status == ChequeStatus.Received && !payment.Chqeue.ChequeBankBatchId.HasValue)
                || (payment.Chqeue.Status == ChequeStatus.Returned && payment.State == State.BouncePayment))
            {
                return new(true, false, true);
            }
        }

        if (payment.State == State.BouncePayment && !payment.ChqeueId.HasValue && payment.Chqeue == null)
            return new(true, false, false);

        return new(false, true, false, "Payment method cannot be changed in its current state.");
    }
}
