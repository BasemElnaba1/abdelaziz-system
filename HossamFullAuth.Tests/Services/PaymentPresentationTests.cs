using HossamFullAuth.Models.Enums;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.Payment;

namespace HossamFullAuth.Tests.Services;

public sealed class PaymentPresentationTests
{
    private static readonly DateTime Today = new(2026, 8, 23);
    private static readonly DateTime FutureDueDate = new(2026, 9, 1);

    [Fact]
    public void PendingUnrecordedCheque_ExposesOnlyRecordPayment()
    {
        var model = Present(State.PendingPayment, hasMethodRecord: false);

        Assert.Equal("Pending", model.StatusBadge.Label);
        Assert.True(model.CanRecordPayment);
        Assert.False(model.CanViewCheque);
        Assert.False(model.CanMarkPaymentBounced);
        Assert.False(model.CanViewReceipt);
    }

    [Fact]
    public void ReceivedCheque_IsContextOnlyAndCannotBeRecordedOrBouncedAgain()
    {
        var model = Present(State.PendingPayment, true, ChequeStatus.Received);

        Assert.Equal("Cheque Received", model.StatusBadge.Label);
        Assert.False(model.CanRecordPayment);
        Assert.False(model.CanMarkPaymentBounced);
        Assert.True(model.CanViewCheque);
        Assert.False(model.CanViewReceipt);
    }

    [Fact]
    public void SentCheque_IsAwaitingBankAndCannotBeRecordedOrBouncedAgain()
    {
        var model = Present(State.PendingPayment, true, ChequeStatus.SentToBank);

        Assert.Equal("Awaiting Bank Clearance", model.StatusBadge.Label);
        Assert.False(model.CanRecordPayment);
        Assert.False(model.CanMarkPaymentBounced);
        Assert.True(model.CanViewCheque);
    }

    [Fact]
    public void WithdrawnChequePayment_IsFinanciallyPaidAndReceiptEnabled()
    {
        var model = Present(State.ClearPayment, true, ChequeStatus.Withdrawn);

        Assert.Equal("Collected", model.StatusBadge.Label);
        Assert.True(model.CanViewReceipt);
        Assert.False(model.CanRecordPayment);
        Assert.True(model.CanViewCheque);
    }

    [Fact]
    public void ReturnedChequePayment_UsesReturnedLabelAndHasNoMutationAction()
    {
        var model = Present(State.BouncePayment, true, ChequeStatus.Returned);

        Assert.Equal("Returned", model.StatusBadge.Label);
        Assert.False(model.CanRecordPayment);
        Assert.False(model.CanMarkPaymentBounced);
        Assert.False(model.CanViewReceipt);
        Assert.True(model.CanViewCheque);
    }

    [Fact]
    public void ReliableInconsistentCombination_IsNotFalselyClassified()
    {
        var model = Present(State.PendingPayment, true, ChequeStatus.Withdrawn);

        Assert.Equal("Requires Review", model.StatusBadge.Label);
        Assert.Equal("ReviewRequired", model.FilterStatus);
    }

    [Fact]
    public void LegacyLinkedCheque_RetainsPersistedFinancialPresentation()
    {
        var model = PaymentPresentationModel.Create(
            State.PendingPayment,
            TypeOfPayment.Cheque,
            FutureDueDate,
            Today,
            true,
            ChequeStatus.SentToBank,
            hasReliableChequeWorkflow: false);

        Assert.Equal("Pending", model.StatusBadge.Label);
        Assert.False(model.CanRecordPayment);
        Assert.True(model.CanViewCheque);
    }

    [Fact]
    public void MappingUsesWorkflowGeneration_NotLaterAuditTimestamp()
    {
        var legacy = PaymentForMapping(workflowGeneration: null);
        legacy.UpdatedDate = DateTime.Now.AddYears(10);

        var legacyView = legacy.CustomizeViewPaymentViewModel();
        var v2View = PaymentForMapping(PaymentWorkflowGeneration.V2)
            .CustomizeViewPaymentViewModel();

        Assert.False(legacyView.HasReliableChequeWorkflow);
        Assert.True(v2View.HasReliableChequeWorkflow);
        var legacyPresentation = PaymentPresentationModel.Create(
            legacy.State,
            legacy.TypeOfPayment,
            legacy.Date,
            Today,
            hasMethodRecord: true,
            legacy.Chqeue.Status,
            legacyView.HasReliableChequeWorkflow);
        Assert.Equal("Pending", legacyPresentation.StatusBadge.Label);
    }

    [Fact]
    public void InconsistentMethodRecord_DoesNotCreateFalseChequeNavigation()
    {
        var model = PaymentPresentationModel.Create(
            State.PendingPayment,
            TypeOfPayment.Cheque,
            FutureDueDate,
            Today,
            hasMethodRecord: true,
            hasLinkedCheque: false);

        Assert.False(model.CanRecordPayment);
        Assert.False(model.CanViewCheque);
        Assert.Equal("Pending", model.StatusBadge.Label);
    }

    [Fact]
    public void PaymentMapping_PreservesExactLinkedChequeIdForNavigation()
    {
        var payment = new Payment
        {
            Id = 12,
            ChqeueId = 47,
            TypeOfPayment = TypeOfPayment.Cheque,
            State = State.PendingPayment,
            Date = FutureDueDate,
            Amount = 500m
        };

        var viewModel = payment.PaymentModelToViewModel();

        Assert.Equal(47, viewModel.ChqeueId);
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public void CollectedCashOrTransfer_DoesNotExposeFinancialEdit(TypeOfPayment method)
    {
        var model = PaymentPresentationModel.Create(
            State.ClearPayment,
            method,
            FutureDueDate,
            Today,
            hasMethodRecord: true,
            financialStatus: FinancialCollectionStatus.Collected);

        Assert.False(model.CanEditPayment);
        Assert.True(model.CanViewReceipt);
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public void NonCollectedCashOrTransfer_RetainsExistingEditAction(TypeOfPayment method)
    {
        var model = PaymentPresentationModel.Create(
            State.PendingPayment,
            method,
            FutureDueDate,
            Today,
            hasMethodRecord: true,
            financialStatus: FinancialCollectionStatus.Outstanding);

        Assert.True(model.CanEditPayment);
    }

    [Theory]
    [InlineData(ChequeStatus.Received, true, true, false)]
    [InlineData(ChequeStatus.SentToBank, false, false, true)]
    [InlineData(ChequeStatus.Withdrawn, false, false, false)]
    [InlineData(ChequeStatus.Returned, false, false, false)]
    public void ChequePresentationActions_FollowLifecycle(
        ChequeStatus status,
        bool canEdit,
        bool canSubmit,
        bool canRecordBankResult)
    {
        var cheque = new ViewChequeViewModel
        {
            Status = status,
            IsReadyForBank = true
        };

        Assert.Equal(canEdit, cheque.CanEditOriginalDetails);
        Assert.Equal(canSubmit, cheque.CanSubmitToBank);
        Assert.Equal(canRecordBankResult, cheque.CanRecordBankResult);
    }

    private static PaymentPresentationModel Present(
        State state,
        bool hasMethodRecord,
        ChequeStatus? chequeStatus = null) => PaymentPresentationModel.Create(
        state,
        TypeOfPayment.Cheque,
        FutureDueDate,
        Today,
        hasMethodRecord,
        chequeStatus,
        hasReliableChequeWorkflow: true,
        financialStatus: (state, chequeStatus) switch
        {
            (State.PendingPayment, null) => FinancialCollectionStatus.Outstanding,
            (State.PendingPayment, ChequeStatus.Received or ChequeStatus.SentToBank) =>
                FinancialCollectionStatus.AwaitingChequeClearance,
            (State.ClearPayment, ChequeStatus.Withdrawn) => FinancialCollectionStatus.Collected,
            (State.BouncePayment, ChequeStatus.Returned) => FinancialCollectionStatus.Returned,
            _ => FinancialCollectionStatus.ReviewRequired
        });

    private static Payment PaymentForMapping(
        PaymentWorkflowGeneration? workflowGeneration)
    {
        var owner = new Owner { Name = "Owner" };
        var project = new Project { Name = "Project", Owner = owner };
        var unit = new Unit { Name = "Unit", Project = project };
        var tenant = new Tenant { FirstName = "Tenant", LastName = "Name" };
        var deposit = new Deposit { DepositType = DepositType.ChequeWithOutDate };
        var contract = new Contract
        {
            CreateContractDate = new DateTime(2026, 1, 1),
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            Tenant = tenant,
            Unit = unit,
            Deposit = deposit
        };
        var cheque = new Cheque
        {
            ChequeNo = "PRESENTATION-1",
            BankName = "Bank",
            ReceivedDate = Today,
            Amount = 500,
            CopyAtt = string.Empty,
            DateOfCollectAtt = string.Empty,
            BankStateAtt = string.Empty,
            Status = ChequeStatus.SentToBank
        };
        return new Payment
        {
            Contract = contract,
            Chqeue = cheque,
            ChqeueId = 1,
            TypeOfPayment = TypeOfPayment.Cheque,
            State = State.PendingPayment,
            Date = FutureDueDate,
            Amount = 500,
            WorkflowGeneration = workflowGeneration
        };
    }
}
