using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Payment;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Tests.Services;

public sealed class PaymentFinancialCollectionEvaluatorTests
{
    private readonly PaymentFinancialCollectionEvaluator _evaluator = new();
    private static readonly DateTime DueDate = new(2026, 6, 1);
    private static readonly DateTime CollectionDate = new(2026, 6, 12);

    [Fact]
    public void V2PendingCashWithoutMethodRecord_IsOutstanding() =>
        AssertStatus(Evaluate(Payment(TypeOfPayment.Cash, State.PendingPayment)), FinancialCollectionStatus.Outstanding);

    [Fact]
    public void V2ClearCashWithMatchingChild_IsCollected()
    {
        var payment = Payment(TypeOfPayment.Cash, State.ClearPayment);
        payment.CashId = 11;
        payment.Cash = Cash(11, CollectionDate);

        var result = Evaluate(payment);

        AssertStatus(result, FinancialCollectionStatus.Collected, true);
        Assert.Equal(CollectionDate, result.CollectionDate);
    }

    [Fact]
    public void ClearCashWithoutChild_RequiresReview() =>
        AssertStatus(Evaluate(Payment(TypeOfPayment.Cash, State.ClearPayment)), FinancialCollectionStatus.ReviewRequired);

    [Fact]
    public void CashWithCompetingTransferRelationship_RequiresReview()
    {
        var payment = Payment(TypeOfPayment.Cash, State.ClearPayment);
        payment.CashId = 11;
        payment.Cash = Cash(11, CollectionDate);
        payment.TransferId = 12;
        payment.Transfer = Transfer(12, CollectionDate);

        AssertStatus(Evaluate(payment), FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void ClearCashUsesReceivedDate_NotPaymentDueDate()
    {
        var payment = Payment(TypeOfPayment.Cash, State.ClearPayment);
        payment.CashId = 11;
        payment.Cash = Cash(11, CollectionDate);

        Assert.Equal(CollectionDate, Evaluate(payment).CollectionDate);
        Assert.NotEqual(DueDate, Evaluate(payment).CollectionDate);
    }

    [Fact]
    public void LegacyClearCashWithMatchingEvidence_IsSafelyCollected()
    {
        var payment = Payment(TypeOfPayment.Cash, State.ClearPayment, legacy: true);
        payment.CashId = 11;
        payment.Cash = Cash(11, CollectionDate);

        AssertStatus(Evaluate(payment), FinancialCollectionStatus.Collected, true);
    }

    [Fact]
    public void PendingCashPlaceholder_RequiresReview()
    {
        var payment = Payment(TypeOfPayment.Cash, State.PendingPayment);
        payment.CashId = 11;
        payment.Cash = Cash(11, CollectionDate);

        AssertStatus(Evaluate(payment), FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void CashAmountMismatch_RequiresReview()
    {
        var payment = Payment(TypeOfPayment.Cash, State.ClearPayment);
        payment.CashId = 11;
        payment.Cash = Cash(11, CollectionDate, amount: 99m);

        AssertStatus(Evaluate(payment), FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void V2PendingTransferWithoutMethodRecord_IsOutstanding() =>
        AssertStatus(Evaluate(Payment(TypeOfPayment.BankTransfer, State.PendingPayment)), FinancialCollectionStatus.Outstanding);

    [Fact]
    public void V2ClearTransferWithMatchingChild_IsCollected()
    {
        var payment = Payment(TypeOfPayment.BankTransfer, State.ClearPayment);
        payment.TransferId = 12;
        payment.Transfer = Transfer(12, CollectionDate);

        var result = Evaluate(payment);

        AssertStatus(result, FinancialCollectionStatus.Collected, true);
        Assert.Equal(CollectionDate, result.CollectionDate);
    }

    [Fact]
    public void TransferWithWrongMethodRelationship_RequiresReview()
    {
        var payment = Payment(TypeOfPayment.BankTransfer, State.ClearPayment);
        payment.CashId = 11;
        payment.Cash = Cash(11, CollectionDate);

        AssertStatus(Evaluate(payment), FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void TransferWithoutStoredCollectionDate_IsCollectedWithWarningAndNoInventedDate()
    {
        var payment = Payment(TypeOfPayment.BankTransfer, State.ClearPayment);
        payment.TransferId = 12;
        payment.Transfer = Transfer(12, null);

        var result = Evaluate(payment);

        AssertStatus(result, FinancialCollectionStatus.Collected, true);
        Assert.Null(result.CollectionDate);
        Assert.True(result.HasWarning);
    }

    [Fact]
    public void LegacyClearTransferWithMatchingEvidence_IsSafelyCollected()
    {
        var payment = Payment(TypeOfPayment.BankTransfer, State.ClearPayment, legacy: true);
        payment.TransferId = 12;
        payment.Transfer = Transfer(12, CollectionDate);

        AssertStatus(Evaluate(payment), FinancialCollectionStatus.Collected, true);
    }

    [Fact]
    public void V2PendingChequeWithoutCheque_IsOutstanding() =>
        AssertStatus(Evaluate(Payment(TypeOfPayment.Cheque, State.PendingPayment)), FinancialCollectionStatus.Outstanding);

    [Fact]
    public void V2PendingReceivedCheque_IsAwaitingClearance()
    {
        var evidence = ChequeEvidence(State.PendingPayment, ChequeStatus.Received);
        AssertStatus(_evaluator.Evaluate(evidence), FinancialCollectionStatus.AwaitingChequeClearance);
    }

    [Fact]
    public void V2PendingSentCheque_IsAwaitingClearance()
    {
        var evidence = ChequeEvidence(State.PendingPayment, ChequeStatus.SentToBank);
        AssertStatus(_evaluator.Evaluate(evidence), FinancialCollectionStatus.AwaitingChequeClearance);
    }

    [Fact]
    public void V2ClearWithdrawnChequeWithValidJournal_IsCollected()
    {
        var result = _evaluator.Evaluate(ChequeEvidence(
            State.ClearPayment,
            ChequeStatus.Withdrawn,
            journal: Journal()));

        AssertStatus(result, FinancialCollectionStatus.Collected, true);
        Assert.Equal(CollectionDate, result.CollectionDate);
        Assert.Equal(500, result.SettlementJournalId);
        Assert.Equal(300, result.SettlementBankAccountId);
    }

    [Fact]
    public void V2ReturnedChequeWithoutJournal_IsReturned()
    {
        var result = _evaluator.Evaluate(ChequeEvidence(State.BouncePayment, ChequeStatus.Returned));
        AssertStatus(result, FinancialCollectionStatus.Returned);
        Assert.Null(result.CollectionDate);
    }

    [Theory]
    [InlineData(State.ClearPayment, ChequeStatus.Received)]
    [InlineData(State.ClearPayment, ChequeStatus.SentToBank)]
    [InlineData(State.PendingPayment, ChequeStatus.Withdrawn)]
    [InlineData(State.BouncePayment, ChequeStatus.Received)]
    [InlineData(State.BouncePayment, ChequeStatus.Withdrawn)]
    public void InvalidV2LifecycleCombination_RequiresReview(State state, ChequeStatus chequeStatus) =>
        AssertStatus(_evaluator.Evaluate(ChequeEvidence(state, chequeStatus)), FinancialCollectionStatus.ReviewRequired);

    [Fact]
    public void V2WithdrawnChequeWithoutJournal_RequiresReview() =>
        AssertStatus(
            _evaluator.Evaluate(ChequeEvidence(State.ClearPayment, ChequeStatus.Withdrawn)),
            FinancialCollectionStatus.ReviewRequired);

    [Fact]
    public void ReturnedChequeWithClearanceJournal_RequiresReview() =>
        AssertStatus(
            _evaluator.Evaluate(ChequeEvidence(State.BouncePayment, ChequeStatus.Returned, Journal())),
            FinancialCollectionStatus.ReviewRequired);

    [Fact]
    public void JournalReferencingWrongPayment_RequiresReview()
    {
        var journal = Journal();
        journal.PaymentId = 999;
        AssertStatus(
            _evaluator.Evaluate(ChequeEvidence(State.ClearPayment, ChequeStatus.Withdrawn, journal)),
            FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void JournalReferencingWrongCheque_RequiresReview()
    {
        var journal = Journal();
        journal.ChequeId = 999;
        AssertStatus(
            _evaluator.Evaluate(ChequeEvidence(State.ClearPayment, ChequeStatus.Withdrawn, journal)),
            FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void JournalWithWrongAmount_RequiresReview()
    {
        var journal = Journal();
        journal.Amount = 99m;
        AssertStatus(
            _evaluator.Evaluate(ChequeEvidence(State.ClearPayment, ChequeStatus.Withdrawn, journal)),
            FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void JournalWithWrongSettlementAccount_RequiresReview()
    {
        var journal = Journal();
        journal.BankAccountId = 301;
        AssertStatus(
            _evaluator.Evaluate(ChequeEvidence(State.ClearPayment, ChequeStatus.Withdrawn, journal)),
            FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void JournalWithWrongSettlementType_RequiresReview()
    {
        var journal = Journal();
        journal.SettlementType = (ChequeSettlementType)999;
        AssertStatus(
            _evaluator.Evaluate(ChequeEvidence(State.ClearPayment, ChequeStatus.Withdrawn, journal)),
            FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void JournalWithConflictingClearanceDate_RequiresReview()
    {
        var journal = Journal();
        journal.SettlementDate = CollectionDate.AddDays(1);
        AssertStatus(
            _evaluator.Evaluate(ChequeEvidence(State.ClearPayment, ChequeStatus.Withdrawn, journal)),
            FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void ChequeAmountMismatch_RequiresReview()
    {
        var evidence = ChequeEvidence(State.PendingPayment, ChequeStatus.Received);
        evidence.Payment.Chqeue!.Amount = 99m;
        AssertStatus(_evaluator.Evaluate(evidence), FinancialCollectionStatus.ReviewRequired);
    }

    [Theory]
    [InlineData(2, 0, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 0, 1)]
    public void MultipleChequeOwnership_RequiresReview(int payments, int deposits, int refunds)
    {
        var evidence = ChequeEvidence(State.PendingPayment, ChequeStatus.Received) with
        {
            ActivePaymentChequeLinks = payments,
            ActiveDepositChequeLinks = deposits,
            ActiveRefundChequeLinks = refunds
        };
        AssertStatus(_evaluator.Evaluate(evidence), FinancialCollectionStatus.ReviewRequired);
    }

    [Theory]
    [InlineData(State.ClearPayment, ChequeStatus.Received)]
    [InlineData(State.ClearPayment, ChequeStatus.SentToBank)]
    [InlineData(State.ClearPayment, ChequeStatus.Withdrawn)]
    [InlineData(State.BouncePayment, ChequeStatus.Received)]
    [InlineData(State.PendingPayment, ChequeStatus.Received)]
    public void RepresentativeLegacyChequeState_RequiresReview(State state, ChequeStatus chequeStatus)
    {
        var evidence = ChequeEvidence(state, chequeStatus, legacy: true);
        AssertStatus(_evaluator.Evaluate(evidence), FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void ChangingLegacyAuditTimestamps_DoesNotChangeEvaluation()
    {
        var evidence = ChequeEvidence(State.PendingPayment, ChequeStatus.Received, legacy: true);
        var before = _evaluator.Evaluate(evidence);
        evidence.Payment.UpdatedDate = new DateTime(2035, 1, 1);
        evidence.Payment.Chqeue!.UpdatedDate = new DateTime(2040, 1, 1);
        var after = _evaluator.Evaluate(evidence);

        Assert.Equal(before, after);
    }

    [Fact]
    public void ChangingLegacyAuditUsers_DoesNotChangeEvaluation()
    {
        var evidence = ChequeEvidence(State.PendingPayment, ChequeStatus.Received, legacy: true);
        var before = _evaluator.Evaluate(evidence);
        evidence.Payment.CreatedByUser = "another-user";
        evidence.Payment.UpdatedByUser = string.Empty;
        evidence.Payment.Chqeue!.CreatedByUser = null!;
        var after = _evaluator.Evaluate(evidence);

        Assert.Equal(before, after);
    }

    [Fact]
    public void LegacyWithdrawnWithoutJournal_IsNotAutomaticallyNotCollected()
    {
        var result = _evaluator.Evaluate(ChequeEvidence(State.ClearPayment, ChequeStatus.Withdrawn, legacy: true));
        Assert.Equal(FinancialCollectionStatus.ReviewRequired, result.Status);
        Assert.False(result.IsCollected);
        Assert.Contains("reconciliation", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DuplicateJournalEvidence_RequiresReview()
    {
        var duplicate = Journal();
        duplicate.Id = 501;
        var evidence = ChequeEvidence(State.ClearPayment, ChequeStatus.Withdrawn, Journal()) with
        {
            SettlementJournals = [Journal(), duplicate]
        };
        AssertStatus(_evaluator.Evaluate(evidence), FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void JournalCannotOverrideInvalidLifecycle()
    {
        AssertStatus(
            _evaluator.Evaluate(ChequeEvidence(State.PendingPayment, ChequeStatus.Received, Journal())),
            FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void JournalAloneDoesNotTurnLegacyPaymentIntoV2()
    {
        AssertStatus(
            _evaluator.Evaluate(ChequeEvidence(State.ClearPayment, ChequeStatus.Withdrawn, Journal(), legacy: true)),
            FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void CasePayment_RequiresReviewAndIsNeverCollected()
    {
        var result = Evaluate(Payment(TypeOfPayment.Cash, State.CasePayment));
        AssertStatus(result, FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void UnknownWorkflowGeneration_RequiresReview()
    {
        var payment = Payment(TypeOfPayment.Cash, State.PendingPayment);
        payment.WorkflowGeneration = (PaymentWorkflowGeneration)999;

        AssertStatus(Evaluate(payment), FinancialCollectionStatus.ReviewRequired);
    }

    [Fact]
    public void PureEvaluation_DoesNotMutateAnyEvidence()
    {
        var evidence = ChequeEvidence(State.ClearPayment, ChequeStatus.Withdrawn, Journal());
        var paymentVersion = evidence.Payment.Version;
        var paymentState = evidence.Payment.State;
        var paymentUpdated = evidence.Payment.UpdatedDate;
        var chequeVersion = evidence.Payment.Chqeue!.Version;
        var chequeStatus = evidence.Payment.Chqeue.Status;
        var chequeUpdated = evidence.Payment.Chqeue.UpdatedDate;
        var accountValue = evidence.Payment.Chqeue.BankAccounts!.AccountValue;
        var journal = evidence.SettlementJournals.Single();
        var journalVersion = journal.Version;
        var journalUpdated = journal.UpdatedDate;

        _evaluator.Evaluate(evidence);

        Assert.Equal(paymentVersion, evidence.Payment.Version);
        Assert.Equal(paymentState, evidence.Payment.State);
        Assert.Equal(paymentUpdated, evidence.Payment.UpdatedDate);
        Assert.Equal(chequeVersion, evidence.Payment.Chqeue.Version);
        Assert.Equal(chequeStatus, evidence.Payment.Chqeue.Status);
        Assert.Equal(chequeUpdated, evidence.Payment.Chqeue.UpdatedDate);
        Assert.Equal(accountValue, evidence.Payment.Chqeue.BankAccounts.AccountValue);
        Assert.Equal(journalVersion, journal.Version);
        Assert.Equal(journalUpdated, journal.UpdatedDate);
    }

    private FinancialCollectionEvaluation Evaluate(PaymentEntity payment) =>
        _evaluator.Evaluate(new PaymentFinancialCollectionEvidence(payment, []));

    private static PaymentEntity Payment(TypeOfPayment method, State state, bool legacy = false) => new()
    {
        Id = 100,
        ContractId = 1,
        Amount = 100m,
        Date = DueDate,
        Type = PaymentType.RentPayment,
        TypeOfPayment = method,
        State = state,
        WorkflowGeneration = legacy ? null : PaymentWorkflowGeneration.V2,
        Notes = string.Empty,
        CreatedByUser = "test-user",
        UpdatedByUser = "test-user"
    };

    private static Cash Cash(int id, DateTime receivedDate, decimal amount = 100m) => new()
    {
        Id = id,
        Amount = amount,
        ReceivedDate = receivedDate,
        BankStateAtt = string.Empty,
        DepositRecAtt = string.Empty,
        CreatedByUser = "test-user",
        UpdatedByUser = "test-user"
    };

    private static Transfer Transfer(int id, DateTime? collectionDate) => new()
    {
        Id = id,
        Amount = 100m,
        DateOfCollect = collectionDate,
        TransferApprovalAtt = string.Empty,
        BankStateAtt = string.Empty,
        CreatedByUser = "test-user",
        UpdatedByUser = "test-user"
    };

    private static PaymentFinancialCollectionEvidence ChequeEvidence(
        State paymentState,
        ChequeStatus chequeStatus,
        ChequeSettlementJournal? journal = null,
        bool legacy = false)
    {
        var payment = Payment(TypeOfPayment.Cheque, paymentState, legacy);
        var cheque = new Cheque
        {
            Id = 200,
            Amount = payment.Amount,
            BankName = "Test Bank",
            ChequeNo = "CHK-200",
            ReceivedDate = new DateTime(2026, 6, 2),
            Status = chequeStatus,
            CopyAtt = string.Empty,
            DateOfCollectAtt = string.Empty,
            BankStateAtt = string.Empty,
            ReturnReason = string.Empty,
            CreatedByUser = "test-user",
            UpdatedByUser = "test-user"
        };

        if (chequeStatus is ChequeStatus.SentToBank or ChequeStatus.Withdrawn or ChequeStatus.Returned)
        {
            var account = new BankAccounts
            {
                Id = 300,
                AccountName = "Collections",
                AccountValue = 1_000m,
                CreatedByUser = "test-user",
                UpdatedByUser = "test-user"
            };
            cheque.DateInsideAccount = new DateTime(2026, 6, 5);
            cheque.BankAccountsId = account.Id;
            cheque.BankAccounts = account;
            cheque.ChequeBankBatchId = 400;
            cheque.BankBatch = new ChequeBankBatch
            {
                Id = 400,
                BatchNumber = "BATCH-400",
                SubmissionDate = cheque.DateInsideAccount.Value,
                BankAccountsId = account.Id,
                BankAccounts = account,
                CreatedByUser = "test-user",
                UpdatedByUser = "test-user"
            };
        }

        if (chequeStatus == ChequeStatus.Withdrawn)
            cheque.DateOfCollect = CollectionDate;
        if (chequeStatus == ChequeStatus.Returned)
        {
            cheque.ReturnedDate = CollectionDate;
            cheque.ReturnReason = "Insufficient funds";
        }

        payment.ChqeueId = cheque.Id;
        payment.Chqeue = cheque;
        return new PaymentFinancialCollectionEvidence(
            payment,
            journal == null ? [] : [journal],
            ActivePaymentChequeLinks: 1);
    }

    private static ChequeSettlementJournal Journal() => new()
    {
        Id = 500,
        ChequeId = 200,
        PaymentId = 100,
        BankAccountId = 300,
        Amount = 100m,
        SettlementType = ChequeSettlementType.Clearance,
        SettlementDate = CollectionDate,
        CreatedByUser = "test-user",
        UpdatedByUser = "test-user"
    };

    private static void AssertStatus(
        FinancialCollectionEvaluation result,
        FinancialCollectionStatus expected,
        bool collected = false)
    {
        Assert.Equal(expected, result.Status);
        Assert.Equal(collected, result.IsCollected);
    }
}
