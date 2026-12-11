using HossamFullAuth.Data;
using HossamFullAuth.Models;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Cash;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Transfer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Payments;

public sealed class PaymentTransactionTests
{
    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task RecordPayment_CashOrTransfer_CreatesOneMethod_ClearsAndPostsOnce(
        TypeOfPayment method)
    {
        await using var scenario = await PaymentScenario.CreateAsync(method);
        Assert.Empty(await scenario.MethodRecords(method));
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());

        var first = scenario.CreateService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(first.Succeeded);
        var payment = await scenario.Payment();
        Assert.Equal(State.ClearPayment, payment.State);
        Assert.Equal(method, payment.TypeOfPayment);
        Assert.Equal(1, await scenario.MethodRecordCount(method));
        Assert.Equal(PaymentScenario.InitialAccountValue + scenario.Amount,
            await scenario.AccountValue());

        var duplicate = scenario.CreateService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(duplicate.Succeeded);
        Assert.Equal(1, await scenario.MethodRecordCount(method));
        Assert.Equal(PaymentScenario.InitialAccountValue + scenario.Amount,
            await scenario.AccountValue());
    }

    [Fact]
    public async Task RecordPayment_Cheque_CreatesReceivedChequeWithoutClearingOrPosting()
    {
        await using var scenario = await PaymentScenario.CreateAsync(TypeOfPayment.Cheque);
        var dueDate = (await scenario.Payment()).Date;
        Assert.Empty(await scenario.Database.Context.Cheques.ToListAsync());

        var result = scenario.CreateService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var payment = await scenario.Payment();
        var cheque = await scenario.Database.Context.Cheques.SingleAsync();
        Assert.Equal(State.PendingPayment, payment.State);
        Assert.Equal(dueDate, payment.Date);
        Assert.Equal(cheque.Id, payment.ChqeueId);
        Assert.Null(payment.CashId);
        Assert.Null(payment.TransferId);
        Assert.Equal(ChequeStatus.Received, cheque.Status);
        Assert.Equal("CH-RECEIVED-1", cheque.ChequeNo);
        Assert.Equal("Issuing Bank", cheque.BankName);
        Assert.Equal(scenario.Amount, cheque.Amount);
        Assert.Equal(PaymentScenario.ReceivedDate, cheque.ReceivedDate);
        Assert.Equal(scenario.BankAccountId, cheque.BankAccountsId);
        Assert.Null(cheque.DateInsideAccount);
        Assert.Null(cheque.DateOfCollect);
        Assert.Null(cheque.ReturnedDate);
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Fact]
    public async Task RecordPayment_ChequeTwice_DoesNotCreateSecondChequeOrPostMoney()
    {
        await using var scenario = await PaymentScenario.CreateAsync(TypeOfPayment.Cheque);
        Assert.True(scenario.CreateService().Record(scenario.Submission()).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var duplicate = scenario.CreateService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(duplicate.Succeeded);
        Assert.Contains(duplicate.Errors,
            error => error.Message.Contains("already has payment method details", StringComparison.Ordinal));
        Assert.Single(await scenario.Database.Context.Cheques.ToListAsync());
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Fact]
    public async Task RecordSelectedCheques_ReceivesOnlySelectedRowsInOneOperation()
    {
        await using var scenario = await PaymentScenario.CreateAsync(TypeOfPayment.Cheque);
        var first = await scenario.Payment();
        var second = TestDataBuilder.Payment(
            first.ContractId, PaymentScenario.PaymentAmount, PaymentScenario.DueDate.AddMonths(1));
        second.Type = first.Type;
        second.State = State.PendingPayment;
        second.TypeOfPayment = TypeOfPayment.Cheque;
        second.WorkflowGeneration = PaymentWorkflowGeneration.V2;
        second.Cash = null!;
        second.CashId = null;
        second.Transfer = null!;
        second.TransferId = null;
        second.Chqeue = null!;
        second.ChqeueId = null;
        scenario.Database.Context.Payments.Add(second);
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();

        var result = scenario.CreateService().RecordSelectedCheques(new BulkChequeReceiptViewModel
        {
            ReceivedDate = PaymentScenario.ReceivedDate,
            Cheques =
            [
                new()
                {
                    Selected = true,
                    PaymentId = first.Id,
                    PaymentVersion = first.Version,
                    BankName = "First Bank",
                    ChequeNo = "BULK-001"
                },
                new()
                {
                    Selected = true,
                    PaymentId = second.Id,
                    PaymentVersion = second.Version,
                    BankName = "Second Bank",
                    ChequeNo = "BULK-002"
                }
            ]
        });
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var payments = await scenario.Database.Context.Payments
            .AsNoTracking().Where(payment => payment.Id == first.Id || payment.Id == second.Id)
            .ToListAsync();
        Assert.All(payments, payment => Assert.NotNull(payment.ChqeueId));
        var cheques = await scenario.Database.Context.Cheques.AsNoTracking()
            .OrderBy(cheque => cheque.ChequeNo).ToListAsync();
        Assert.Equal(["BULK-001", "BULK-002"], cheques.Select(cheque => cheque.ChequeNo));
        Assert.All(cheques, cheque => Assert.Equal(ChequeStatus.Received, cheque.Status));
        Assert.All(cheques, cheque => Assert.Equal(scenario.BankAccountId, cheque.BankAccountsId));
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Fact]
    public async Task RecordSelectedCheques_WithoutChequeMetadata_UsesProjectBankAccount()
    {
        await using var scenario = await PaymentScenario.CreateAsync(TypeOfPayment.Cheque);
        var payment = await scenario.Payment();

        var result = scenario.CreateService().RecordSelectedCheques(new BulkChequeReceiptViewModel
        {
            ReceivedDate = PaymentScenario.ReceivedDate,
            Cheques =
            [
                new()
                {
                    Selected = true,
                    PaymentId = payment.Id,
                    PaymentVersion = payment.Version
                }
            ]
        });
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var cheque = await scenario.Database.Context.Cheques.AsNoTracking().SingleAsync();
        Assert.Equal(string.Empty, cheque.BankName);
        Assert.Equal(string.Empty, cheque.ChequeNo);
        Assert.Equal(scenario.BankAccountId, cheque.BankAccountsId);
    }

    [Fact]
    public async Task RecordSelectedCheques_WhenAnyRowAlreadyReceived_ReceivesNothingElse()
    {
        await using var scenario = await PaymentScenario.CreateAsync(TypeOfPayment.Cheque);
        var alreadyReceived = scenario.Submission();
        Assert.True(scenario.CreateService().Record(alreadyReceived).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        var pending = await scenario.Payment();
        var another = TestDataBuilder.Payment(
            pending.ContractId, PaymentScenario.PaymentAmount, PaymentScenario.DueDate.AddMonths(1));
        another.Type = pending.Type;
        another.State = State.PendingPayment;
        another.TypeOfPayment = TypeOfPayment.Cheque;
        another.WorkflowGeneration = PaymentWorkflowGeneration.V2;
        another.Cash = null!;
        another.CashId = null;
        another.Transfer = null!;
        another.TransferId = null;
        another.Chqeue = null!;
        another.ChqeueId = null;
        scenario.Database.Context.Payments.Add(another);
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();

        var result = scenario.CreateService().RecordSelectedCheques(new BulkChequeReceiptViewModel
        {
            ReceivedDate = PaymentScenario.ReceivedDate,
            Cheques =
            [
                new()
                {
                    Selected = true,
                    PaymentId = another.Id,
                    PaymentVersion = another.Version,
                    BankName = "New Bank",
                    ChequeNo = "MUST-NOT-SAVE"
                },
                new()
                {
                    Selected = true,
                    PaymentId = pending.Id,
                    PaymentVersion = pending.Version,
                    BankName = "Old Bank",
                    ChequeNo = "DUPLICATE"
                }
            ]
        });
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(result.Succeeded);
        Assert.Single(await scenario.Database.Context.Cheques.AsNoTracking().ToListAsync());
        Assert.Null((await scenario.Database.Context.Payments.AsNoTracking()
            .SingleAsync(payment => payment.Id == another.Id)).ChqeueId);
    }

    [Fact]
    public async Task RecordSelectedCheques_DuplicateSubmission_DoesNotDoubleReceive()
    {
        await using var scenario = await PaymentScenario.CreateAsync(TypeOfPayment.Cheque);
        var receipt = new BulkChequeReceiptViewModel
        {
            ReceivedDate = PaymentScenario.ReceivedDate,
            Cheques =
            [
                new()
                {
                    Selected = true,
                    PaymentId = scenario.PaymentId,
                    PaymentVersion = scenario.Version,
                    BankName = "Issuing Bank",
                    ChequeNo = "BULK-ONCE"
                }
            ]
        };

        Assert.True(scenario.CreateService().RecordSelectedCheques(receipt).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();
        var duplicate = scenario.CreateService().RecordSelectedCheques(receipt);
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(duplicate.Succeeded);
        Assert.Single(await scenario.Database.Context.Cheques.AsNoTracking().ToListAsync());
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Theory]
    [InlineData(State.BouncePayment)]
    [InlineData(State.CasePayment)]
    public async Task RecordPayment_NonPendingState_IsRejectedWithoutReposting(State state)
    {
        await using var scenario = await PaymentScenario.CreateAsync(
            TypeOfPayment.Cash, state: state, includeExistingMethod: true);
        var initialMethodCount = await scenario.MethodRecordCount(TypeOfPayment.Cash);

        var result = scenario.CreateService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors,
            error => error.Message.Contains("Only an unrecorded pending payment", StringComparison.Ordinal));
        Assert.Equal(state, (await scenario.Payment()).State);
        Assert.Equal(initialMethodCount, await scenario.MethodRecordCount(TypeOfPayment.Cash));
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Fact]
    public async Task RecordPayment_LegacyPendingPaymentWithLinkedCheque_IsRejected()
    {
        await using var scenario = await PaymentScenario.CreateAsync(
            TypeOfPayment.Cheque, includeExistingMethod: true);

        var result = scenario.CreateService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(result.Succeeded);
        Assert.Single(await scenario.Database.Context.Cheques.ToListAsync());
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Fact]
    public async Task RecordPayment_WithDifferentMethod_IsRejected()
    {
        await using var scenario = await PaymentScenario.CreateAsync(TypeOfPayment.Cash);
        var submission = scenario.Submission();
        submission.TypeOfPayment = TypeOfPayment.BankTransfer;
        submission.Cash = null;
        submission.Transfer = new ViewTransferViewModel
        {
            Amount = scenario.Amount,
            DateOfCollect = PaymentScenario.ReceivedDate
        };

        var result = scenario.CreateService().Record(submission);
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(result.Succeeded);
        Assert.Empty(await scenario.Database.Context.Cash.ToListAsync());
        Assert.Empty(await scenario.Database.Context.Transfers.ToListAsync());
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task RecordPayment_WhenPersistenceFails_RollsBackMethodPaymentAndAccount(
        TypeOfPayment method)
    {
        var failure = new FailingSaveChangesInterceptor();
        await using var scenario = await PaymentScenario.CreateAsync(
            method, interceptor: failure);
        failure.FailOnNextSave();

        Assert.Throws<TestPersistenceException>(() =>
            scenario.CreateService().Record(scenario.Submission()));
        scenario.Database.Context.ChangeTracker.Clear();

        var payment = await scenario.Payment();
        Assert.Equal(State.PendingPayment, payment.State);
        Assert.Null(payment.CashId);
        Assert.Null(payment.TransferId);
        Assert.Equal(0, await scenario.MethodRecordCount(method));
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task RecordPayment_RentWithoutProjectAccount_IsRejectedBeforeFinancialChanges(
        TypeOfPayment method)
    {
        await using var scenario = await PaymentScenario.CreateAsync(
            method, includeProjectAccount: false);

        var result = scenario.CreateService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(result.Succeeded);
        var expectedMessage = method == TypeOfPayment.Cash
            ? IPaymentRoutingService.MissingCashBoxMessage
            : IPropertyBankAccountResolver.MissingAccountMessage;
        Assert.Contains(result.Errors, error => error.Message == expectedMessage);
        var payment = await scenario.Payment();
        Assert.Equal(State.PendingPayment, payment.State);
        Assert.Null(payment.CashId);
        Assert.Null(payment.TransferId);
        Assert.Equal(0, await scenario.MethodRecordCount(method));
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task RecordPayment_RentWithDeletedProjectAccount_IsRejectedBeforeFinancialChanges(
        TypeOfPayment method)
    {
        await using var scenario = await PaymentScenario.CreateAsync(
            method, deleteBankAccount: true);

        var result = scenario.CreateService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(result.Succeeded);
        var expectedMessage = method == TypeOfPayment.Cash
            ? IPaymentRoutingService.MissingCashBoxMessage
            : IPropertyBankAccountResolver.MissingAccountMessage;
        Assert.Contains(result.Errors, error => error.Message == expectedMessage);
        var payment = await scenario.Payment();
        Assert.Equal(State.PendingPayment, payment.State);
        Assert.Null(payment.CashId);
        Assert.Null(payment.TransferId);
        Assert.Equal(0, await scenario.MethodRecordCount(method));
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task RecordPayment_NonRent_PreservesReceiptEvidenceWithoutRentAccountPosting(
        TypeOfPayment method)
    {
        await using var scenario = await PaymentScenario.CreateAsync(
            method,
            includeProjectAccount: false,
            paymentType: PaymentType.VatPayment);

        var result = scenario.CreateService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var payment = await scenario.Payment();
        Assert.Equal(State.ClearPayment, payment.State);
        Assert.Equal(1, await scenario.MethodRecordCount(method));
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task RecordPayment_WhenBankAccountVersionIsStale_RollsBackEverything(
        TypeOfPayment method)
    {
        var concurrency = new BankAccountConcurrencyInterceptor();
        await using var scenario = await PaymentScenario.CreateAsync(method, interceptor: concurrency);
        concurrency.FailNextBankAccountSave();

        var result = scenario.CreateService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors,
            error => error.Message.Contains("Bank Account was changed", StringComparison.Ordinal));
        var payment = await scenario.Payment();
        Assert.Equal(State.PendingPayment, payment.State);
        Assert.Null(payment.CashId);
        Assert.Null(payment.TransferId);
        Assert.Equal(0, await scenario.MethodRecordCount(method));
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash, -1)]
    [InlineData(TypeOfPayment.Cash, 1)]
    [InlineData(TypeOfPayment.BankTransfer, -1)]
    [InlineData(TypeOfPayment.BankTransfer, 1)]
    [InlineData(TypeOfPayment.Cheque, -1)]
    [InlineData(TypeOfPayment.Cheque, 1)]
    public async Task RecordPayment_NonExactAmount_IsRejectedWithoutPartialRecords(
        TypeOfPayment method,
        int difference)
    {
        await using var scenario = await PaymentScenario.CreateAsync(method);
        var submission = scenario.Submission();
        SetSubmittedAmount(submission, scenario.Amount + difference);

        var result = scenario.CreateService().Record(submission);
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors,
            error => error.Message.Contains("must exactly match", StringComparison.Ordinal));
        var payment = await scenario.Payment();
        Assert.Equal(State.PendingPayment, payment.State);
        Assert.Null(payment.CashId);
        Assert.Null(payment.TransferId);
        Assert.Null(payment.ChqeueId);
        Assert.Equal(0, await scenario.MethodRecordCount(method));
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task EditPayment_CollectedCashOrTransfer_IsRejectedByBackendWithoutMutation(
        TypeOfPayment method)
    {
        await using var scenario = await PaymentScenario.CreateAsync(method);
        Assert.True(scenario.CreateService().Record(scenario.Submission()).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();
        var before = await scenario.PaymentWithMethods();
        var methodId = method == TypeOfPayment.Cash ? before.CashId : before.TransferId;
        var methodAmount = method == TypeOfPayment.Cash
            ? before.Cash!.Amount
            : before.Transfer!.Amount;

        var result = scenario.CreateManager().EditPayment(new EditPaymentViewModel
        {
            Id = scenario.PaymentId,
            Version = Guid.NewGuid(),
            ContractId = before.ContractId,
            TypeOfPayment = method,
            Amount = before.Amount + 250,
            Cash = method == TypeOfPayment.Cash
                ? new ViewCashViewModel
                {
                    Id = methodId!.Value,
                    Amount = before.Amount + 250,
                    ReceivedDate = PaymentScenario.ReceivedDate.AddDays(1)
                }
                : null,
            Transfer = method == TypeOfPayment.BankTransfer
                ? new ViewTransferViewModel
                {
                    Id = methodId!.Value,
                    Amount = before.Amount + 250,
                    DateOfCollect = PaymentScenario.ReceivedDate.AddDays(1)
                }
                : null
        });
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors,
            error => error.Message.Contains("cannot be financially edited", StringComparison.Ordinal));
        var after = await scenario.PaymentWithMethods();
        Assert.Equal(State.ClearPayment, after.State);
        Assert.Equal(PaymentScenario.PaymentAmount, after.Amount);
        Assert.Equal(methodId, method == TypeOfPayment.Cash ? after.CashId : after.TransferId);
        Assert.Equal(methodAmount,
            method == TypeOfPayment.Cash ? after.Cash!.Amount : after.Transfer!.Amount);
        Assert.Equal(PaymentScenario.InitialAccountValue + PaymentScenario.PaymentAmount,
            await scenario.AccountValue());
    }

    [Fact]
    public async Task RecordPayment_WithStaleVersion_ReturnsConcurrencyMessageAndRollsBack()
    {
        await using var scenario = await PaymentScenario.CreateAsync(TypeOfPayment.Cash);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(scenario.Database.Connection)
            .Options;
        await using (var otherContext = new AppDbContext(options, new FixedCurrentUser()))
        {
            var changed = await otherContext.Payments.SingleAsync(item => item.Id == scenario.PaymentId);
            changed.Notes = "changed elsewhere";
            await otherContext.SaveChangesAsync();
        }
        scenario.Database.Context.ChangeTracker.Clear();

        var result = scenario.CreateService().Record(scenario.Submission());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors,
            error => error.Message.Contains("changed by another user", StringComparison.Ordinal));
        Assert.Empty(await scenario.Database.Context.Cash.ToListAsync());
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Equal(PaymentScenario.InitialAccountValue, await scenario.AccountValue());
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    [InlineData(TypeOfPayment.Cheque)]
    public async Task RecordingLegacyPayment_DoesNotAssignV2(TypeOfPayment method)
    {
        await using var scenario = await PaymentScenario.CreateAsync(
            method, workflowGeneration: null);

        Assert.True(scenario.CreateService().Record(scenario.Submission()).Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Null((await scenario.Payment()).WorkflowGeneration);
    }

    [Fact]
    public async Task OrdinaryLegacyEdit_PreservesNullWorkflowGeneration()
    {
        await using var scenario = await PaymentScenario.CreateAsync(
            TypeOfPayment.Cash, workflowGeneration: null);
        var payment = await scenario.Payment();
        payment.Notes = "ordinary edit";

        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Null((await scenario.Payment()).WorkflowGeneration);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(99)]
    public async Task ExistingV2Payment_WorkflowGenerationCannotBeChanged(int? generation)
    {
        await using var scenario = await PaymentScenario.CreateAsync(TypeOfPayment.Cash);
        var payment = await scenario.Payment();
        payment.WorkflowGeneration = generation.HasValue
            ? (PaymentWorkflowGeneration)generation.Value
            : null;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Database.Context.SaveChangesAsync());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Equal(PaymentWorkflowGeneration.V2,
            (await scenario.Payment()).WorkflowGeneration);
    }

    [Fact]
    public async Task ExistingLegacyPayment_CannotBeUpgradedToV2()
    {
        await using var scenario = await PaymentScenario.CreateAsync(
            TypeOfPayment.Cash, workflowGeneration: null);
        var payment = await scenario.Payment();
        payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            scenario.Database.Context.SaveChangesAsync());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Null((await scenario.Payment()).WorkflowGeneration);
    }

    private static void SetSubmittedAmount(ViewPaymentViewModel submission, decimal amount)
    {
        switch (submission.TypeOfPayment)
        {
            case TypeOfPayment.Cash:
                submission.Cash!.Amount = amount;
                break;
            case TypeOfPayment.BankTransfer:
                submission.Transfer!.Amount = amount;
                break;
            case TypeOfPayment.Cheque:
                submission.Chqeue!.Amount = amount;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(submission.TypeOfPayment));
        }
    }

    [Fact]
    public async Task ManualApplicationPaymentCreation_AssignsV2AtInsertion()
    {
        await using var scenario = await PaymentScenario.CreateAsync(TypeOfPayment.Cash);
        var existing = await scenario.Payment();

        Assert.True(scenario.CreateManager().CreateNew(new CreatePaymentViewModel
        {
            ContractId = existing.ContractId,
            Amount = 250,
            Date = existing.Date.AddMonths(1),
            State = State.PendingPayment,
            Type = PaymentType.RentPayment,
            TypeOfPayment = TypeOfPayment.Cash,
            Notes = string.Empty
        }));
        scenario.Database.Context.ChangeTracker.Clear();

        var created = await scenario.Database.Context.Payments
            .OrderByDescending(item => item.Id)
            .FirstAsync();
        Assert.Equal(PaymentWorkflowGeneration.V2, created.WorkflowGeneration);
        Assert.Equal(State.PendingPayment, created.State);
        Assert.Null(created.CashId);
        Assert.Null(created.TransferId);
        Assert.Null(created.ChqeueId);
    }

    [Fact]
    public async Task DetachedOrFormStyleWorkflowGenerationValue_IsNeverPersisted()
    {
        await using var scenario = await PaymentScenario.CreateAsync(
            TypeOfPayment.Cash, workflowGeneration: null);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(scenario.Database.Connection)
            .Options;
        await using (var context = new AppDbContext(options, new FixedCurrentUser()))
        {
            var detached = await context.Payments.AsNoTracking()
                .SingleAsync(item => item.Id == scenario.PaymentId);
            detached.WorkflowGeneration = PaymentWorkflowGeneration.V2;
            detached.Notes = "detached edit";
            context.Update(detached);
            await context.SaveChangesAsync();
        }
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Null((await scenario.Payment()).WorkflowGeneration);
        Assert.Null(typeof(ViewPaymentViewModel).GetProperty(nameof(Payment.WorkflowGeneration)));
        Assert.Null(typeof(CreatePaymentViewModel).GetProperty(nameof(Payment.WorkflowGeneration)));
        Assert.Null(typeof(EditPaymentViewModel).GetProperty(nameof(Payment.WorkflowGeneration)));
    }

    private sealed class PaymentScenario : IAsyncDisposable
    {
        public const decimal InitialAccountValue = 5_000;
        public const decimal PaymentAmount = 1_000;
        public static readonly DateTime DueDate = new(2026, 2, 1);
        public static readonly DateTime ReceivedDate = new(2026, 2, 10);

        private PaymentScenario(
            SqliteTestDatabase database,
            int paymentId,
            int bankAccountId,
            Guid version,
            TypeOfPayment method)
        {
            Database = database;
            PaymentId = paymentId;
            BankAccountId = bankAccountId;
            Version = version;
            Method = method;
        }

        public SqliteTestDatabase Database { get; }
        public int PaymentId { get; }
        public int BankAccountId { get; }
        public Guid Version { get; }
        public TypeOfPayment Method { get; }
        public decimal Amount => PaymentAmount;

        public static async Task<PaymentScenario> CreateAsync(
            TypeOfPayment method,
            State state = State.PendingPayment,
            bool includeExistingMethod = false,
            IInterceptor? interceptor = null,
            PaymentWorkflowGeneration? workflowGeneration = PaymentWorkflowGeneration.V2,
            bool includeProjectAccount = true,
            bool deleteBankAccount = false,
            PaymentType paymentType = PaymentType.RentPayment)
        {
            var database = await SqliteTestDatabase.CreateAsync(
                interceptor == null ? null : [interceptor]);
            await TestDataBuilder.SeedAuditUserAsync(database.Context);

            var ownerUser = TestDataBuilder.User(
                $"payment-owner-{Guid.NewGuid():N}", $"payment-owner-{Guid.NewGuid():N}@example.test");
            var owner = TestDataBuilder.Owner(ownerUser.Id, "Payment Owner");
            database.Context.AddRange(ownerUser, owner);
            await database.Context.SaveChangesAsync();

            var isCash = method == TypeOfPayment.Cash;
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = isCash ? "Payment Cash Box" : "Payment Collection Account",
                AccountType = isCash ? PropertyAccountType.Cash : PropertyAccountType.Bank,
                AccountValue = InitialAccountValue,
            });
            database.Context.BankAccounts.Add(account);

            BankAccounts? primaryBank = null;
            if (isCash)
            {
                primaryBank = TestDataBuilder.Audit(new BankAccounts
                {
                    AccountName = "Payment Primary Bank",
                    AccountType = PropertyAccountType.Bank,
                    AccountValue = InitialAccountValue,
                });
                database.Context.BankAccounts.Add(primaryBank);
            }
            await database.Context.SaveChangesAsync();

            var project = TestDataBuilder.Project("Payment Project");
            project.OwnerId = owner.Id;
            project.BankAccountsId = includeProjectAccount
                ? (isCash ? primaryBank!.Id : account.Id)
                : null;
            var tenant = TestDataBuilder.Tenant("payment");
            var deposit = TestDataBuilder.Deposit();
            database.Context.AddRange(project, tenant, deposit);
            await database.Context.SaveChangesAsync();

            if (includeProjectAccount && isCash)
            {
                database.Context.PropertyBankAccounts.Add(TestDataBuilder.Audit(new PropertyBankAccount
                {
                    ProjectId = project.Id,
                    BankAccountId = account.Id,
                    AccountName = account.AccountName,
                    AccountType = PropertyAccountType.Cash,
                    RoutingRole = RoutingRole.CashCollection,
                    IsDefault = true,
                    IsActive = true
                }));
                await database.Context.SaveChangesAsync();
            }

            var unit = TestDataBuilder.Unit(project.Id, "PAY-1", UnitState.Occupied);
            database.Context.Units.Add(unit);
            await database.Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(
                unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            database.Context.Contracts.Add(contract);
            await database.Context.SaveChangesAsync();

            var payment = TestDataBuilder.Payment(contract.Id, PaymentAmount, DueDate, state);
            payment.Type = paymentType;
            payment.WorkflowGeneration = workflowGeneration;
            payment.TypeOfPayment = method;
            payment.Cash = null!;
            payment.CashId = null;
            payment.Transfer = null!;
            payment.TransferId = null;
            payment.Chqeue = null!;
            payment.ChqeueId = null;
            if (includeExistingMethod)
                AttachMethod(payment, method);

            database.Context.Payments.Add(payment);
            await database.Context.SaveChangesAsync();
            if (deleteBankAccount)
            {
                account.IsDeleted = true;
                await database.Context.SaveChangesAsync();
            }
            database.Context.ChangeTracker.Clear();
            return new PaymentScenario(database, payment.Id, account.Id, payment.Version, method);
        }

        public ViewPaymentViewModel Submission() => new()
        {
            Id = PaymentId,
            Version = Version,
            Amount = Amount,
            TypeOfPayment = Method,
            Notes = "received",
            Cash = Method == TypeOfPayment.Cash
                ? new ViewCashViewModel
                {
                    Amount = Amount,
                    ReceivedDate = ReceivedDate,
                    DateInsideAccount = ReceivedDate
                }
                : null,
            Chqeue = Method == TypeOfPayment.Cheque
                ? new ViewChequeViewModel
                {
                    Amount = Amount,
                    ReceivedDate = ReceivedDate,
                    BankName = "Issuing Bank",
                    ChequeNo = "CH-RECEIVED-1"
                }
                : null,
            Transfer = Method == TypeOfPayment.BankTransfer
                ? new ViewTransferViewModel
                {
                    Amount = Amount,
                    DateOfCollect = ReceivedDate
                }
                : null
        };

        public PaymentRecordingService CreateService() => new(
            Database.UnitOfWork,
            new FakeFileStorageService(),
            new FixedCurrentUser(),
            NullLogger<PaymentRecordingService>.Instance,
            new PaymentFinancialCollectionEvaluator(Database.Context));

        public PaymentManagerService CreateManager() => new(
            Database.UnitOfWork,
            new FakeFileStorageService(),
            NullLogger<PaymentManagerService>.Instance,
            new FixedCurrentUser(),
            new FakeEmailService(),
            CreateService());

        public Task<Payment> Payment() => Database.Context.Payments
            .SingleAsync(item => item.Id == PaymentId);

        public Task<Payment> PaymentWithMethods() => Database.Context.Payments
            .Include(item => item.Cash)
            .Include(item => item.Transfer)
            .SingleAsync(item => item.Id == PaymentId);

        public async Task<decimal> AccountValue() => (await Database.Context.BankAccounts
            .SingleAsync(item => item.Id == BankAccountId)).AccountValue;

        public async Task<int> MethodRecordCount(TypeOfPayment method) => method switch
        {
            TypeOfPayment.Cash => await Database.Context.Cash.CountAsync(),
            TypeOfPayment.BankTransfer => await Database.Context.Transfers.CountAsync(),
            TypeOfPayment.Cheque => await Database.Context.Cheques.CountAsync(),
            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };

        public async Task<IReadOnlyList<BaseModel>> MethodRecords(TypeOfPayment method) => method switch
        {
            TypeOfPayment.Cash => await Database.Context.Cash.Cast<BaseModel>().ToListAsync(),
            TypeOfPayment.BankTransfer => await Database.Context.Transfers.Cast<BaseModel>().ToListAsync(),
            TypeOfPayment.Cheque => await Database.Context.Cheques.Cast<BaseModel>().ToListAsync(),
            _ => throw new ArgumentOutOfRangeException(nameof(method))
        };

        private static void AttachMethod(Payment payment, TypeOfPayment method)
        {
            switch (method)
            {
                case TypeOfPayment.Cash:
                    payment.Cash = TestDataBuilder.Audit(new Cash
                    {
                        Amount = PaymentAmount,
                        ReceivedDate = ReceivedDate,
                        BankStateAtt = string.Empty,
                        DepositRecAtt = string.Empty
                    });
                    break;
                case TypeOfPayment.BankTransfer:
                    payment.Transfer = TestDataBuilder.Audit(new Transfer
                    {
                        Amount = PaymentAmount,
                        DateOfCollect = ReceivedDate,
                        BankStateAtt = string.Empty,
                        TransferApprovalAtt = string.Empty
                    });
                    break;
                case TypeOfPayment.Cheque:
                    payment.Chqeue = TestDataBuilder.Audit(new Cheque
                    {
                        Amount = PaymentAmount,
                        ReceivedDate = ReceivedDate,
                        BankName = "Legacy Bank",
                        ChequeNo = "LEGACY-1",
                        CopyAtt = string.Empty,
                        DateOfCollectAtt = string.Empty,
                        BankStateAtt = string.Empty,
                        Status = ChequeStatus.Received
                    });
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(method));
            }
        }

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }

    private sealed class BankAccountConcurrencyInterceptor : SaveChangesInterceptor
    {
        private bool _failNextBankAccountSave;

        public void FailNextBankAccountSave() => _failNextBankAccountSave = true;

        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            MakeBankAccountOriginalVersionStale(eventData.Context);
            return result;
        }

        private void MakeBankAccountOriginalVersionStale(DbContext? context)
        {
            if (!_failNextBankAccountSave || context == null) return;

            EntityEntry<BankAccounts>? accountEntry = context.ChangeTracker
                .Entries<BankAccounts>()
                .SingleOrDefault(entry => entry.State == EntityState.Modified);
            if (accountEntry == null) return;

            _failNextBankAccountSave = false;
            accountEntry.Property(account => account.Version).OriginalValue = Guid.NewGuid();
        }
    }
}
