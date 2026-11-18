using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.ChequeWithOutDate;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Deposit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.TaxPayment;
using Type = HossamFullAuth.Models.Enums.Type;

namespace HossamFullAuth.Tests.Integration.Contracts;

public sealed class ContractTransactionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReturnedCheque_NotifiesTenant_ThenClearsExactlyOncePreservingHistory(bool emailSucceeds)
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var context = scenario.Database.Context;
        var model = scenario.Model();
        model.TypeOfPayment = TypeOfPayment.Cheque;
        Assert.True(scenario.CreateService(new StubTaxPaymentManager()).CreateContract(model, scenario.Schedule()).Succeeded);
        var cheque = await context.Cheques.SingleAsync();
        var email = new FakeEmailService { Succeeds = emailSucceeds };
        var notifications = new HossamFullAuth.Services.Email.TenantEmailService(context, email,
            TimeProvider.System, NullLogger<HossamFullAuth.Services.Email.TenantEmailService>.Instance);
        var manager = new HossamFullAuth.Services.Cheques.ChequeManagerService(
            scenario.Database.UnitOfWork, new FixedCurrentUser(),
            new HossamFullAuth.Services.Accounts.BankAccountSelectionService(context), tenantEmailService: notifications);
        Assert.True(manager.CreateBankBatch(manager.GetCreateBankBatch([cheque.Id], DateTime.Today)!).Succeeded);
        var returned = manager.GetWorkflow(cheque.Id, HossamFullAuth.ViewModels.Cheque.ChequeWorkflowOperation.Return, DateTime.Today)!;
        Assert.False(manager.MarkReturned(returned).Succeeded);
        Assert.Empty(email.Sent);
        returned.ReturnReason = "Insufficient funds <bank>";
        var result = manager.MarkReturned(returned);
        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(emailSucceeds, result.NotificationWarning == null);
        Assert.Single(email.Sent);
        var log = await context.Set<TenantEmailLog>().SingleAsync();
        Assert.Equal(emailSucceeds, log.Success);
        Assert.Contains("Insufficient funds &lt;bank&gt;", log.Message);
        Assert.Contains(cheque.ChequeNo, log.Message);
        Assert.Equal(State.BouncePayment, (await context.Payments.SingleAsync()).State);
        Assert.Equal(50000m, (await context.BankAccounts.SingleAsync()).AccountValue);
        Assert.Empty(await context.ChequeSettlementJournals.ToListAsync());
        Assert.False(manager.MarkReturned(returned).Succeeded);
        Assert.Single(email.Sent);
        var clearance = manager.GetWorkflow(cheque.Id, HossamFullAuth.ViewModels.Cheque.ChequeWorkflowOperation.Withdraw, DateTime.Today)!;
        Assert.NotNull(clearance);
        Assert.True(manager.MarkWithdrawn(clearance).Succeeded);
        context.ChangeTracker.Clear();
        var cleared = await context.Cheques.SingleAsync();
        Assert.Equal(ChequeStatus.Withdrawn, cleared.Status);
        Assert.Equal(DateTime.Today, cleared.ReturnedDate);
        Assert.Equal(returned.ReturnReason, cleared.ReturnReason);
        Assert.Equal(State.ClearPayment, (await context.Payments.SingleAsync()).State);
        Assert.Equal(62000m, (await context.BankAccounts.SingleAsync()).AccountValue);
        Assert.Single(await context.ChequeSettlementJournals.ToListAsync());
        Assert.False(manager.MarkWithdrawn(clearance).Succeeded);
        Assert.Equal(62000m, (await context.BankAccounts.SingleAsync()).AccountValue);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public async Task BatchClearance_ProcessesExactlySelectedChequesAtomically(int selectedCount, bool invalidSecondPayment)
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var model = scenario.Model();
        model.TypeOfPayment = TypeOfPayment.Cheque;
        model.NoOfPayments = 2;
        Assert.True(scenario.CreateService(new StubTaxPaymentManager()).CreateContract(model, scenario.ScheduleTwo()).Succeeded);
        var manager = new HossamFullAuth.Services.Cheques.ChequeManagerService(scenario.Database.UnitOfWork,
            new FixedCurrentUser(), new HossamFullAuth.Services.Accounts.BankAccountSelectionService(scenario.Database.Context),
            new FakeFileStorageService());
        var ids = await scenario.Database.Context.Cheques.OrderBy(cheque => cheque.Id).Select(cheque => cheque.Id).ToArrayAsync();
        var batch = manager.CreateBankBatch(manager.GetCreateBankBatch(ids, DateTime.Today)!);
        Assert.True(batch.Succeeded);
        if (invalidSecondPayment)
        {
            var second = await scenario.Database.Context.Payments.SingleAsync(payment => payment.ChqeueId == ids[1]);
            second.State = State.BouncePayment;
            await scenario.Database.Context.SaveChangesAsync();
        }
        var form = manager.GetBatchClearance(batch.BatchId!.Value, ids.Take(selectedCount).ToArray())!;
        var result = manager.ClearBatch(form);
        Assert.Equal(!invalidSecondPayment, result.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();
        var clearedCount = invalidSecondPayment ? 0 : selectedCount;
        Assert.Equal(clearedCount, await scenario.Database.Context.Cheques.CountAsync(cheque => cheque.Status == ChequeStatus.Withdrawn));
        Assert.Equal(2 - clearedCount, await scenario.Database.Context.Cheques.CountAsync(cheque => cheque.Status == ChequeStatus.SentToBank));
        Assert.Equal(50000m + clearedCount * 6000m, (await scenario.Database.Context.BankAccounts.SingleAsync()).AccountValue);
        Assert.Equal(clearedCount, await scenario.Database.Context.ChequeSettlementJournals.CountAsync());
        Assert.Equal(clearedCount, await scenario.Database.Context.BankAccountTransactions.CountAsync(posting => posting.PaymentId != null));
        Assert.Null(manager.GetBatchClearance(batch.BatchId.Value, [ids[0], ids[0]]));
        Assert.Null(manager.GetBatchClearance(batch.BatchId.Value + 100, [ids[0]]));
        if (!invalidSecondPayment)
        {
            Assert.False(manager.ClearBatch(form).Succeeded);
            Assert.Equal(50000m + clearedCount * 6000m, (await scenario.Database.Context.BankAccounts.AsNoTracking().SingleAsync()).AccountValue);
        }
    }

    [Fact]
    public async Task AddNote_AppendsRepeatedlyAndRejectsBlankNotes()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager());
        var model = scenario.Model();
        model.Notes = "Original agreement note";
        var created = service.CreateContract(model, scenario.Schedule());
        Assert.True(created.Succeeded);
        var id = created.ContractId!.Value;
        Assert.True(service.AddNote(id, "First follow-up").Succeeded);
        Assert.True(service.AddNote(id, "Second follow-up").Succeeded);
        Assert.False(service.AddNote(id, "  ").Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();
        var stored = await scenario.Database.Context.Contracts.SingleAsync(contract => contract.Id == id);
        Assert.Equal(string.Join(Environment.NewLine + Environment.NewLine,
            "Original agreement note", "First follow-up", "Second follow-up"), stored.Notes);
        Assert.Single(await scenario.Database.Context.Payments.ToListAsync());
    }

    [Fact]
    public async Task CreateContract_ValidWorkflow_PersistsCompleteGraphAtomically()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var taxes = new StubTaxPaymentManager();
        var service = scenario.CreateService(taxes);

        var result = service.CreateContract(scenario.Model(), scenario.Schedule());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var contract = await databaseContract(scenario, result.ContractId!.Value);
        Assert.Equal(UnitState.Occupied, contract.Unit.State);
        Assert.Single(contract.Payments);
        Assert.Equal(State.PendingPayment, contract.Payments.Single().State);
        Assert.Equal(PaymentWorkflowGeneration.V2,
            contract.Payments.Single().WorkflowGeneration);
        Assert.Single(await scenario.Database.Context.UnitHistories
            .Where(history => history.UnitId == scenario.UnitId).ToListAsync());
        Assert.Single(await scenario.Database.Context.Deposits.ToListAsync());
        Assert.Equal(1, taxes.GenerateCalls);
    }

    [Fact]
    public async Task SecurityDeposit_IsSeparateFromContractOutstandingAndPaidStatus()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager());

        var result = service.CreateContract(scenario.Model(), scenario.Schedule());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var contract = await scenario.Database.Context.Contracts.AsNoTracking()
            .SingleAsync(item => item.Id == result.ContractId);
        var payment = await scenario.Database.Context.Payments
            .SingleAsync(item => item.ContractId == result.ContractId);
        var evaluator = new PaymentFinancialCollectionEvaluator(scenario.Database.Context);
        var financial = await evaluator.EvaluateManyAsync([payment.Id]);
        Assert.Equal(12_000m, contract.ContractAmount);
        Assert.Equal(12_000m, payment.Amount);
        Assert.Equal(FinancialCollectionStatus.Outstanding, financial[payment.Id].Status);
        Assert.False(await service.AreAllPaymentsCollectedAsync(contract.Id));

        var deposit = await scenario.Database.Context.Deposits.AsNoTracking()
            .Include(item => item.ChequeWithOutDate)
            .SingleAsync(item => item.Id == contract.DepositId);
        Assert.Equal(1_000m, deposit.ChequeWithOutDate.Amount);

        payment.State = State.ClearPayment;
        payment.Cash = TestDataBuilder.Audit(new Cash
        {
            Amount = 12_000m,
            ReceivedDate = new DateTime(2026, 1, 2),
            BankStateAtt = string.Empty,
            DepositRecAtt = string.Empty
        });
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(await service.AreAllPaymentsCollectedAsync(contract.Id));
        Assert.Equal(1_000m, await scenario.Database.Context.ChequeWithOutDates
            .Where(item => item.Id == deposit.ChequeWithOutDateId)
            .Select(item => item.Amount)
            .SingleAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreatedCheque_UsesExistingSubmissionAndSettlementWorkflow(bool returned)
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var model = scenario.Model();
        model.TypeOfPayment = TypeOfPayment.Cheque;
        var result = scenario.CreateService(new StubTaxPaymentManager()).CreateContract(model, scenario.Schedule());
        Assert.True(result.Succeeded);
        var cheque = await scenario.Database.Context.Cheques.SingleAsync();
        var manager = new HossamFullAuth.Services.Cheques.ChequeManagerService(
            scenario.Database.UnitOfWork, new FixedCurrentUser(),
            new HossamFullAuth.Services.Accounts.BankAccountSelectionService(scenario.Database.Context));
        var batch = manager.GetCreateBankBatch([cheque.Id], DateTime.Today);
        Assert.NotNull(batch);
        Assert.True(manager.CreateBankBatch(batch).Succeeded);
        var operation = manager.GetWorkflow(cheque.Id,
            returned ? HossamFullAuth.ViewModels.Cheque.ChequeWorkflowOperation.Return : HossamFullAuth.ViewModels.Cheque.ChequeWorkflowOperation.Withdraw,
            DateTime.Today)!;
        operation.ReturnReason = returned ? "Bank returned cheque" : "";
        var processed = returned ? manager.MarkReturned(operation) : manager.MarkWithdrawn(operation);
        Assert.True(processed.Succeeded, processed.Error);
        scenario.Database.Context.ChangeTracker.Clear();
        Assert.Equal(returned ? ChequeStatus.Returned : ChequeStatus.Withdrawn,
            (await scenario.Database.Context.Cheques.SingleAsync()).Status);
        Assert.Equal(returned ? 50000m : 62000m, (await scenario.Database.Context.BankAccounts.SingleAsync()).AccountValue);
        var repeat = returned ? manager.MarkReturned(operation) : manager.MarkWithdrawn(operation);
        Assert.False(repeat.Succeeded);
        Assert.Equal(returned ? 0 : 1, await scenario.Database.Context.ChequeSettlementJournals.CountAsync());
    }

    [Fact]
    public async Task CreateContract_ChequeWithoutProjectBankAccountRollsBackEverything()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var project = await scenario.Database.Context.Projects.SingleAsync();
        project.BankAccountsId = null;
        await scenario.Database.Context.SaveChangesAsync();
        var model = scenario.Model();
        model.TypeOfPayment = TypeOfPayment.Cheque;
        var result = scenario.CreateService(new StubTaxPaymentManager()).CreateContract(model, scenario.Schedule());
        Assert.False(result.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();
        Assert.Empty(await scenario.Database.Context.Contracts.ToListAsync());
        Assert.Empty(await scenario.Database.Context.Payments.ToListAsync());
        Assert.Empty(await scenario.Database.Context.Cheques.ToListAsync());
        Assert.Empty(await scenario.Database.Context.Deposits.ToListAsync());
        Assert.Empty(await scenario.Database.Context.UnitHistories.ToListAsync());
        Assert.Equal(UnitState.Vacant, (await scenario.Database.Context.Units.SingleAsync()).State);
    }

    [Fact]
    public async Task CreateContract_CreatesReceivedChequesWithIssuingBanksWithoutPostingMoney()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var model = scenario.Model();
        model.TypeOfPayment = TypeOfPayment.Cheque;
        model.NoOfPayments = 2;
        var schedule = scenario.ScheduleTwo() with { BankNames = ["First Bank", "Second Bank"], ChequeNumbers = ["001", "002"] };
        var service = scenario.CreateService(new StubTaxPaymentManager());
        var result = service.CreateContract(model, schedule);
        Assert.True(result.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();
        var payments = await scenario.Database.Context.Payments.OrderBy(payment => payment.Date).ToListAsync();
        Assert.Equal(new[] { "First Bank", "Second Bank" }, payments.Select(payment => payment.ScheduledChequeBankName));
        Assert.Equal(new[] { "001", "002" }, payments.Select(payment => payment.ScheduledChequeNumber));
        Assert.All(payments, payment => { Assert.NotNull(payment.ChqeueId); Assert.Equal(State.PendingPayment, payment.State); });
        var cheques = await scenario.Database.Context.Cheques.OrderBy(cheque => cheque.Id).ToListAsync();
        Assert.Equal(2, cheques.Count);
        Assert.All(cheques, cheque => { Assert.Equal(ChequeStatus.Received, cheque.Status); Assert.Equal(6000m, cheque.Amount); });
        Assert.Equal(new[] { "First Bank", "Second Bank" }, cheques.Select(cheque => cheque.BankName));
        Assert.Empty(await scenario.Database.Context.BankAccountTransactions.Where(posting => posting.PaymentId != null).ToListAsync());
        Assert.Empty(await scenario.Database.Context.ChequeSettlementJournals.ToListAsync());
        Assert.Equal(50000m, (await scenario.Database.Context.BankAccounts.SingleAsync()).AccountValue);
        var loaded = service.Get(result.ContractId!.Value);
        Assert.Contains(loaded.Payments, payment => payment.ScheduledChequeBankName == "Second Bank");
        Assert.Equal(2, service.BuildEditViewModel(result.ContractId.Value)!.RentInstallmentCount);
    }

    [Theory]
    [InlineData(TypeOfPayment.Cash)]
    [InlineData(TypeOfPayment.BankTransfer)]
    public async Task CreateContract_SchedulesPendingObligationWithoutCreatingMethodRecord(
        TypeOfPayment method)
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var model = scenario.Model();
        model.TypeOfPayment = method;

        var result = scenario.CreateService(new StubTaxPaymentManager())
            .CreateContract(model, scenario.Schedule());
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var payment = await scenario.Database.Context.Payments.SingleAsync();
        Assert.Equal(State.PendingPayment, payment.State);
        Assert.Equal(PaymentWorkflowGeneration.V2, payment.WorkflowGeneration);
        Assert.Equal(method, payment.TypeOfPayment);
        Assert.Null(payment.CashId);
        Assert.Null(payment.TransferId);
        Assert.Null(payment.ChqeueId);
        Assert.Empty(await scenario.Database.Context.Cash.ToListAsync());
        Assert.Empty(await scenario.Database.Context.Transfers.ToListAsync());
        Assert.Empty(await scenario.Database.Context.Cheques.ToListAsync());

        var loaded = scenario.CreateService(new StubTaxPaymentManager())
            .Get(result.ContractId!.Value);
        Assert.NotNull(loaded);
        Assert.Single(loaded.Payments);
    }

    [Fact]
    public async Task CreateContract_WhenLaterTaxStepFails_RollsBackEntireOperation()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager(throwOnGenerate: true));

        Assert.Throws<TestPersistenceException>(() =>
            service.CreateContract(scenario.Model(), scenario.Schedule()));
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.Empty(await scenario.Database.Context.Contracts.ToListAsync());
        Assert.Empty(await scenario.Database.Context.Payments.ToListAsync());
        Assert.Empty(await scenario.Database.Context.UnitHistories.ToListAsync());
        Assert.Empty(await scenario.Database.Context.Deposits.ToListAsync());
        Assert.Equal(UnitState.Vacant, await scenario.Database.Context.Units
            .Where(unit => unit.Id == scenario.UnitId)
            .Select(unit => unit.State)
            .SingleAsync());
    }

    [Fact]
    public async Task CreateContract_WithVat_GeneratesTaxPaymentWithoutAttachment()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var model = scenario.Model();
        model.NoOfPayments = 2;
        model.HossamFullAuthTaxes = HossamFullAuthTaxes.WithTaxes;
        var taxes = new TaxPaymentManagerService(
            scenario.Database.UnitOfWork,
            new FixedCurrentUser());

        var result = scenario.CreateService(taxes).CreateContract(
            model,
            new ContractPaymentScheduleSubmission(
                ["0", "0"],
                ["2026-01-01", "2026-01-01"],
                ["12000", "600"],
                ["1", "0"],
                [State.PendingPayment.ToString(), State.PendingPayment.ToString()],
                [],
                []));
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var taxPayment = await scenario.Database.Context.TaxPayments.SingleAsync();
        Assert.Equal(600m, taxPayment.Amount);
        Assert.Null(taxPayment.TaxAttachment);
    }

    [Fact]
    public async Task RenewContract_ValidWorkflow_ClosesOldAndCreatesCompleteNewContract()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager());
        var created = service.CreateContract(scenario.Model(), scenario.Schedule());
        Assert.True(created.Succeeded);
        await scenario.ClearPaymentsAsync();
        var renewal = await scenario.RenewalModelAsync(created.ContractId!.Value);

        var result = await service.RenewContractAsync(renewal, scenario.Schedule("2027-01-01"));
        scenario.Database.Context.ChangeTracker.Clear();

        Assert.True(result.Succeeded);
        var contracts = await scenario.Database.Context.Contracts
            .Include(contract => contract.Payments)
            .OrderBy(contract => contract.Id)
            .ToListAsync();
        Assert.Equal(2, contracts.Count);
        Assert.Equal(ContractState.ReNew, contracts[0].ContractState);
        Assert.Equal(ContractState.New, contracts[1].ContractState);
        Assert.Single(contracts[1].Payments);
        Assert.Equal(PaymentWorkflowGeneration.V2,
            contracts[1].Payments.Single().WorkflowGeneration);
        Assert.Equal(2, await scenario.Database.Context.UnitHistories.CountAsync());
    }

    [Fact]
    public async Task ExtendingExistingSchedule_CreatesOnlyNewObligationAsV2()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager());
        var created = service.CreateContract(scenario.Model(), scenario.Schedule());
        Assert.True(created.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();
        var contract = await scenario.Database.Context.Contracts
            .Include(item => item.Payments)
            .SingleAsync(item => item.Id == created.ContractId);
        var existing = contract.Payments.Single();
        var existingView = existing.PaymentModelToViewModel();
        var extension = new HossamFullAuth.ViewModels.Payment.ViewPaymentViewModel
        {
            ContractId = contract.Id,
            Amount = 500,
            Date = existing.Date.AddMonths(1),
            Type = PaymentType.RentPayment,
            TypeOfPayment = TypeOfPayment.Cash,
            State = State.PendingPayment,
            Notes = string.Empty
        };

        service.ContractPayments(
            [existingView, extension], contract.Payments, TypeOfPayment.Cash);
        scenario.Database.Context.ChangeTracker.Clear();

        var payments = await scenario.Database.Context.Payments
            .OrderBy(item => item.Id)
            .ToListAsync();
        Assert.Equal(2, payments.Count);
        Assert.All(payments,
            item => Assert.Equal(PaymentWorkflowGeneration.V2, item.WorkflowGeneration));
    }

    [Fact]
    public async Task UpdateContract_UnrecordedV2Obligation_CanBeEdited_ButStaleVersionIsRejected()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager());
        var created = service.CreateContract(scenario.Model(), scenario.Schedule());
        var edit = scenario.EditModel(service, created.ContractId!.Value);
        var originalPayments = edit.Payments.ToList();
        edit.ContractAmount = 12_500m;
        edit.Payments.Single().Amount = 12_500m;

        var updated = await service.UpdateContractAsync(edit, scenario.EditSchedule(edit, originalPayments));

        Assert.True(updated.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();
        var stored = await scenario.Database.Context.Payments.SingleAsync();
        Assert.Equal(12_500m, stored.Amount);
        Assert.Equal(State.PendingPayment, stored.State);
        Assert.Equal(PaymentWorkflowGeneration.V2, stored.WorkflowGeneration);
        Assert.Null(stored.CashId);
        Assert.Null(stored.TransferId);
        Assert.Null(stored.ChqeueId);

        edit.ContractAmount = 13_000m;
        edit.Payments.Single().Amount = 13_000m;
        var stale = await service.UpdateContractAsync(edit, scenario.EditSchedule(edit, originalPayments));
        Assert.False(stale.Succeeded);
        Assert.Contains(stale.Errors, error => error.Message.Contains("changed by another user"));
        scenario.Database.Context.ChangeTracker.Clear();
        Assert.Equal(12_500m, await scenario.Database.Context.Payments.Select(payment => payment.Amount).SingleAsync());
    }

    [Fact]
    public async Task UpdateContract_CollectedPaymentChange_IsRejectedWithoutFinancialMutation()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager());
        var created = service.CreateContract(scenario.Model(), scenario.Schedule());
        var payment = await scenario.Database.Context.Payments.SingleAsync();
        payment.State = State.ClearPayment;
        payment.Cash = TestDataBuilder.Audit(new Cash
        {
            Amount = payment.Amount,
            ReceivedDate = new DateTime(2026, 2, 2),
            BankStateAtt = string.Empty,
            DepositRecAtt = string.Empty
        });
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();

        var edit = scenario.EditModel(service, created.ContractId!.Value);
        var originalPayments = edit.Payments.ToList();
        edit.ContractAmount = 13_000m;
        edit.Payments.Single().Amount = 13_000m;
        var beforeCashCount = await scenario.Database.Context.Cash.CountAsync();

        var result = await service.UpdateContractAsync(edit, scenario.EditSchedule(edit, originalPayments));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.Message.Contains("collected payments"));
        scenario.Database.Context.ChangeTracker.Clear();
        var stored = await scenario.Database.Context.Payments.SingleAsync();
        Assert.Equal(12_000m, stored.Amount);
        Assert.Equal(State.ClearPayment, stored.State);
        Assert.NotNull(stored.CashId);
        Assert.Equal(beforeCashCount, await scenario.Database.Context.Cash.CountAsync());
    }

    [Theory]
    [InlineData(ChequeStatus.Received, State.PendingPayment, "banking lifecycle")]
    [InlineData(ChequeStatus.SentToBank, State.PendingPayment, "banking lifecycle")]
    [InlineData(ChequeStatus.Returned, State.BouncePayment, "returned cheque history")]
    public async Task UpdateContract_ChequeLifecycleEvidence_ProtectsOriginalObligation(
        ChequeStatus chequeStatus,
        State paymentState,
        string expectedMessage)
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager());
        var created = service.CreateContract(scenario.Model(), scenario.Schedule());
        await scenario.AttachChequeAsync(chequeStatus, paymentState);

        var edit = scenario.EditModel(service, created.ContractId!.Value);
        var originalPayments = edit.Payments.ToList();
        var originalChequeId = edit.Payments.Single().ChqeueId;
        edit.Payments.Single().Date = edit.Payments.Single().Date.AddDays(3);

        var result = await service.UpdateContractAsync(edit, scenario.EditSchedule(edit, originalPayments));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.Message.Contains(expectedMessage));
        scenario.Database.Context.ChangeTracker.Clear();
        var stored = await scenario.Database.Context.Payments.SingleAsync();
        Assert.Equal(new DateTime(2026, 1, 1), stored.Date);
        Assert.Equal(originalChequeId, stored.ChqeueId);
        Assert.Equal(paymentState, stored.State);
        Assert.Single(await scenario.Database.Context.Cheques.ToListAsync());
    }

    [Fact]
    public async Task UpdateContract_ReviewRequiredPayment_IsRejectedWithoutCreatingReconciliationCase()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager());
        var created = service.CreateContract(scenario.Model(), scenario.Schedule());
        var payment = await scenario.Database.Context.Payments.SingleAsync();
        payment.Cash = TestDataBuilder.Audit(new Cash
        {
            Amount = payment.Amount,
            ReceivedDate = payment.Date,
            BankStateAtt = string.Empty,
            DepositRecAtt = string.Empty
        });
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();
        var edit = scenario.EditModel(service, created.ContractId!.Value);
        var originals = edit.Payments.ToList();
        edit.Payments.Single().Date = edit.Payments.Single().Date.AddDays(1);

        var result = await service.UpdateContractAsync(edit, scenario.EditSchedule(edit, originals));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.Message.Contains("financial reconciliation"));
        Assert.Empty(await scenario.Database.Context.FinancialReconciliationCases.ToListAsync());
    }

    [Fact]
    public async Task UpdateContract_LegacyReviewRequiredCheque_IsRejected()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager());
        var created = service.CreateContract(scenario.Model(), scenario.Schedule());
        await scenario.AttachChequeAsync(ChequeStatus.Received, State.PendingPayment);
        var paymentId = await scenario.Database.Context.Payments.Select(payment => payment.Id).SingleAsync();
        await scenario.Database.Context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Payment SET WorkflowGeneration = NULL WHERE Id = {paymentId}");
        scenario.Database.Context.ChangeTracker.Clear();
        var edit = scenario.EditModel(service, created.ContractId!.Value);
        var originals = edit.Payments.ToList();
        edit.Payments.Single().Date = edit.Payments.Single().Date.AddDays(1);

        var result = await service.UpdateContractAsync(edit, scenario.EditSchedule(edit, originals));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.Message.Contains("financial reconciliation"));
        Assert.Empty(await scenario.Database.Context.FinancialReconciliationCases.ToListAsync());
    }

    [Fact]
    public async Task UpdateContract_MutableAndCollectedRows_FailsAtomicallyWithoutPartialUpdate()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager());
        var model = scenario.Model();
        model.NoOfPayments = 2;
        var created = service.CreateContract(model, scenario.ScheduleTwo());
        var first = await scenario.Database.Context.Payments.OrderBy(payment => payment.Id).FirstAsync();
        first.State = State.ClearPayment;
        first.Cash = TestDataBuilder.Audit(new Cash
        {
            Amount = first.Amount,
            ReceivedDate = new DateTime(2026, 1, 2),
            BankStateAtt = string.Empty,
            DepositRecAtt = string.Empty
        });
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();
        var edit = scenario.EditModel(service, created.ContractId!.Value);
        var originals = edit.Payments.ToList();
        var rows = edit.Payments.OrderBy(payment => payment.Id).ToList();
        rows[0].Amount = 5_000m;
        rows[1].Amount = 7_000m;

        var result = await service.UpdateContractAsync(edit, scenario.EditSchedule(edit, originals));

        Assert.False(result.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();
        var stored = await scenario.Database.Context.Payments.AsNoTracking()
            .OrderBy(payment => payment.Id).ToListAsync();
        Assert.Equal([6_000m, 6_000m], stored.Select(payment => payment.Amount).ToArray());
        Assert.All(stored, payment => Assert.False(payment.IsDeleted));
        Assert.Single(await scenario.Database.Context.Cash.ToListAsync());
    }

    [Fact]
    public async Task UpdateContract_UnrecordedV2Obligation_CanBeRemovedWithoutMethodCreation()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager());
        var model = scenario.Model();
        model.NoOfPayments = 2;
        var created = service.CreateContract(model, scenario.ScheduleTwo());
        var edit = scenario.EditModel(service, created.ContractId!.Value);
        var originals = edit.Payments.ToList();
        var retained = edit.Payments.OrderBy(payment => payment.Id).First();
        retained.Amount = 12_000m;
        edit.Payments = [retained];
        edit.NoOfPayments = 1;

        var result = await service.UpdateContractAsync(edit, scenario.EditSchedule(edit, originals));

        Assert.True(result.Succeeded);
        scenario.Database.Context.ChangeTracker.Clear();
        var allPayments = await scenario.Database.Context.Payments.AsNoTracking().ToListAsync();
        Assert.Single(allPayments, payment => !payment.IsDeleted);
        Assert.Single(allPayments, payment => payment.IsDeleted);
        Assert.Equal(12_000m, allPayments.Single(payment => !payment.IsDeleted).Amount);
        Assert.Empty(await scenario.Database.Context.Cash.ToListAsync());
        Assert.Empty(await scenario.Database.Context.Transfers.ToListAsync());
        Assert.Empty(await scenario.Database.Context.Cheques.ToListAsync());
    }

    [Fact]
    public async Task RenewContract_WhenLaterTaxStepFails_RollsBackOldAndNewContractChanges()
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var initialService = scenario.CreateService(new StubTaxPaymentManager());
        var created = initialService.CreateContract(scenario.Model(), scenario.Schedule());
        await scenario.ClearPaymentsAsync();
        var renewal = await scenario.RenewalModelAsync(created.ContractId!.Value);
        var failingService = scenario.CreateService(new StubTaxPaymentManager(throwOnGenerate: true));

        await Assert.ThrowsAsync<TestPersistenceException>(() =>
            failingService.RenewContractAsync(renewal, scenario.Schedule("2027-01-01")));
        scenario.Database.Context.ChangeTracker.Clear();

        var contracts = await scenario.Database.Context.Contracts.ToListAsync();
        Assert.Single(contracts);
        Assert.Equal(ContractState.New, contracts[0].ContractState);
        Assert.Single(await scenario.Database.Context.Payments.ToListAsync());
        Assert.Single(await scenario.Database.Context.UnitHistories.ToListAsync());
    }

    [Theory]
    [InlineData("upcoming")]
    [InlineData("pending")]
    [InlineData("returned")]
    [InlineData("awaiting-clearance")]
    [InlineData("unpaid-clear-state")]
    public async Task RenewContract_WithAnyIncompletePayment_IsBlockedWithoutChanges(string status)
    {
        await using var scenario = await ContractScenario.CreateAsync();
        var service = scenario.CreateService(new StubTaxPaymentManager());
        var model = scenario.Model();
        model.NoOfPayments = 2;
        var created = service.CreateContract(model, scenario.ScheduleTwo());
        Assert.True(created.Succeeded);
        await scenario.ClearPaymentsAsync();
        var payment = await scenario.Database.Context.Payments.OrderBy(p => p.Id).LastAsync();
        payment.CashId = null;
        payment.Cash = null!;
        payment.State = status == "unpaid-clear-state" ? State.ClearPayment : State.PendingPayment;
        if (status == "unpaid-clear-state")
        {
            payment.Cash = TestDataBuilder.Audit(new Cash
            {
                Amount = payment.Amount / 2,
                ReceivedDate = DateTime.Today,
                BankStateAtt = string.Empty,
                DepositRecAtt = string.Empty
            });
        }
        if (status == "upcoming")
            payment.Date = DateTime.Today.AddYears(2);
        if (status is "returned" or "awaiting-clearance")
        {
            payment.TypeOfPayment = TypeOfPayment.Cheque;
            payment.State = status == "returned" ? State.BouncePayment : State.PendingPayment;
            payment.Chqeue = TestDataBuilder.Audit(new Cheque
            {
                Amount = payment.Amount,
                BankName = "Bank",
                ChequeNo = "RENEWAL-BLOCKED",
                ReceivedDate = DateTime.Today,
                Status = status == "returned" ? ChequeStatus.Returned : ChequeStatus.Received,
                DateInsideAccount = status == "returned" ? DateTime.Today : null,
                ReturnedDate = status == "returned" ? DateTime.Today : null,
                ReturnReason = status == "returned" ? "Insufficient funds" : string.Empty,
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                BankStateAtt = string.Empty
            });
        }
        await scenario.Database.Context.SaveChangesAsync();
        var renewal = await scenario.RenewalModelAsync(created.ContractId!.Value);

        var result = await service.RenewContractAsync(renewal, scenario.Schedule("2027-01-01"));

        Assert.False(result.Succeeded);
        Assert.Equal("Contract cannot be renewed until all payments are completed.",
            Assert.Single(result.Errors).Message);
        scenario.Database.Context.ChangeTracker.Clear();
        Assert.Equal(ContractState.New, (await scenario.Database.Context.Contracts.SingleAsync()).ContractState);
        Assert.Equal(2, await scenario.Database.Context.Payments.CountAsync());
        Assert.Single(await scenario.Database.Context.UnitHistories.ToListAsync());
    }

    private static Task<Contract> databaseContract(ContractScenario scenario, int id) =>
        scenario.Database.Context.Contracts
            .Include(contract => contract.Unit)
            .Include(contract => contract.Payments)
            .SingleAsync(contract => contract.Id == id);

    private sealed class ContractScenario : IAsyncDisposable
    {
        private ContractScenario(SqliteTestDatabase database, int unitId, int tenantId)
        {
            Database = database;
            UnitId = unitId;
            TenantId = tenantId;
        }

        public SqliteTestDatabase Database { get; }
        public int UnitId { get; }
        public int TenantId { get; }

        public static async Task<ContractScenario> CreateAsync()
        {
            var database = await SqliteTestDatabase.CreateAsync();
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Contract Owner");
            var tenant = TestDataBuilder.Tenant("contract", Type.HossamFullAuth);
            database.Context.AddRange(owner, tenant);
            await database.Context.SaveChangesAsync();
            var account = TestDataBuilder.Audit(new BankAccounts { AccountName = "Contract Bank", AccountValue = 50000m });
            database.Context.BankAccounts.Add(account);
            await database.Context.SaveChangesAsync();
            var project = TestDataBuilder.Project("Contract Project");
            project.BankAccountsId = account.Id;
            project.OwnerId = owner.Id;
            database.Context.Projects.Add(project);
            await database.Context.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id, "CONTRACT-1");
            database.Context.Units.Add(unit);
            await database.Context.SaveChangesAsync();
            return new ContractScenario(database, unit.Id, tenant.Id);
        }

        public CreateContractViewModel Model() => new()
        {
            CreateDate = new DateTime(2026, 1, 1),
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            UnitId = UnitId,
            TenantId = TenantId,
            ContractAmount = 12_000,
            TawtheeqNo = "TEST-1",
            NoOfPayments = 1,
            TypeOfPayment = TypeOfPayment.Cash,
            HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes,
            Notes = string.Empty,
            SignAtt = string.Empty,
            TawtheeqAtt = string.Empty,
            Deposit = new ViewDepositViewModel
            {
                DepositType = DepositType.ChequeWithOutDate,
                ChequeWithOutDate = new ViewChequeWithOutDateViewModel { Amount = 1_000 }
            }
        };

        public ContractPaymentScheduleSubmission Schedule(string date = "2026-01-01") => new(
            ["0"],
            [date],
            ["12000"],
            ["1"],
            [State.PendingPayment.ToString()],
            [],
            []);

        public ContractPaymentScheduleSubmission ScheduleTwo() => new(
            ["0", "0"],
            ["2026-01-01", "2026-02-01"],
            ["6000", "6000"],
            ["1", "1"],
            [State.PendingPayment.ToString(), State.PendingPayment.ToString()],
            [],
            []);

        public EditContractViewModel EditModel(ContractManagerService service, int contractId)
        {
            Database.Context.ChangeTracker.Clear();
            var current = service.Get(contractId)!;
            return new EditContractViewModel
            {
                Id = current.Id,
                Version = current.Version,
                CreateDate = current.CreateDate,
                StartDate = current.StartDate,
                EndDate = current.EndDate,
                UnitId = current.UnitId,
                TenantId = current.TenantId,
                ContractAmount = current.ContractAmount,
                TawtheeqNo = current.TawtheeqNo,
                NoOfPayments = current.NoOfPayments,
                TypeOfPayment = current.TypeOfPayment,
                HossamFullAuthTaxes = current.HossamFullAuthTaxes,
                DepositId = current.DepositId,
                ContractState = current.ContractState,
                SignAtt = current.SignAtt,
                TawtheeqAtt = current.TawtheeqAtt,
                InvoiceNo = current.InvoiceNo,
                Notes = current.Notes,
                Payments = current.Payments.OrderBy(payment => payment.Id).ToList()
            };
        }

        public ContractPaymentScheduleSubmission EditSchedule(
            EditContractViewModel model,
            IReadOnlyCollection<HossamFullAuth.ViewModels.Payment.ViewPaymentViewModel> originalPayments) => new(
            model.Payments.Select(payment => payment.Id.ToString()).ToArray(),
            model.Payments.Select(payment => payment.Date.ToString("yyyy-MM-dd")).ToArray(),
            model.Payments.Select(payment => payment.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray(),
            model.Payments.Select(payment => ((int)payment.Type).ToString()).ToArray(),
            model.Payments.Select(payment => payment.State.ToString()).ToArray(),
            [],
            [],
            originalPayments.Select(payment => payment.Id.ToString()).ToArray(),
            originalPayments.Select(payment => payment.Version.ToString()).ToArray());

        public async Task AttachChequeAsync(ChequeStatus status, State paymentState)
        {
            Database.Context.ChangeTracker.Clear();
            var payment = await Database.Context.Payments.SingleAsync();
            BankAccounts? account = null;
            ChequeBankBatch? batch = null;
            if (status is ChequeStatus.SentToBank or ChequeStatus.Returned)
            {
                var ownerId = await Database.Context.Owners.Select(owner => owner.Id).SingleAsync();
                account = TestDataBuilder.Audit(new BankAccounts
                {
                    AccountName = "Contract Clearing",
                    AccountValue = 5_000m
                });
                Database.Context.BankAccounts.Add(account);
                await Database.Context.SaveChangesAsync();
                batch = TestDataBuilder.Audit(new ChequeBankBatch
                {
                    BatchNumber = $"CONTRACT-{Guid.NewGuid():N}",
                    SubmissionDate = new DateTime(2026, 1, 2),
                    BankAccountsId = account.Id,
                    Notes = string.Empty,
                    BankReceiptReference = string.Empty,
                    BankReceiptAttachment = string.Empty
                });
                Database.Context.ChequeBankBatches.Add(batch);
                await Database.Context.SaveChangesAsync();
            }

            payment.TypeOfPayment = TypeOfPayment.Cheque;
            payment.State = paymentState;
            payment.Chqeue = TestDataBuilder.Audit(new Cheque
            {
                BankName = "Tenant Bank",
                ChequeNo = "CONTRACT-CHEQUE",
                ReceivedDate = new DateTime(2026, 1, 1),
                DateInsideAccount = status == ChequeStatus.Received ? null : new DateTime(2026, 1, 2),
                Amount = payment.Amount,
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                BankStateAtt = string.Empty,
                Status = status,
                ReturnedDate = status == ChequeStatus.Returned ? new DateTime(2026, 1, 3) : null,
                ReturnReason = status == ChequeStatus.Returned ? "Insufficient funds" : string.Empty,
                BankAccountsId = account?.Id,
                ChequeBankBatchId = batch?.Id
            });
            await Database.Context.SaveChangesAsync();
            Database.Context.ChangeTracker.Clear();
        }

        public async Task ClearPaymentsAsync()
        {
            foreach (var payment in await Database.Context.Payments.ToListAsync())
            {
                payment.State = State.ClearPayment;
                payment.Cash = TestDataBuilder.Audit(new Cash
                {
                    Amount = payment.Amount,
                    ReceivedDate = new DateTime(2026, 1, 2),
                    BankStateAtt = string.Empty,
                    DepositRecAtt = string.Empty
                });
            }
            await Database.Context.SaveChangesAsync();
            Database.Context.ChangeTracker.Clear();
        }

        public async Task<CreateContractViewModel> RenewalModelAsync(int contractId)
        {
            Database.Context.ChangeTracker.Clear();
            var current = await Database.Context.Contracts
                .AsNoTracking()
                .SingleAsync(contract => contract.Id == contractId);
            return new CreateContractViewModel
            {
                Id = current.Id,
                CreateDate = new DateTime(2026, 12, 1),
                StartDate = new DateTime(2027, 1, 1),
                EndDate = new DateTime(2027, 12, 31),
                UnitId = current.UnitId,
                TenantId = current.TenantId,
                DepositId = current.DepositId,
                ContractAmount = current.ContractAmount,
                TawtheeqNo = "TEST-RENEWAL",
                NoOfPayments = 1,
                TypeOfPayment = TypeOfPayment.Cash,
                HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes,
                Notes = string.Empty,
                SignAtt = string.Empty,
                TawtheeqAtt = string.Empty,
                Deposit = new ViewDepositViewModel
                {
                    Id = current.DepositId,
                    DepositType = DepositType.ChequeWithOutDate,
                    ChequeWithOutDate = new ViewChequeWithOutDateViewModel { Amount = 1_000 }
                }
            };
        }

        public ContractManagerService CreateService(ITaxPaymentManagerService taxes) => new(
            Database.UnitOfWork,
            taxes,
            new FakeFileStorageService(),
            NullLogger<ContractManagerService>.Instance,
            new FixedCurrentUser(),
            new FakeEmailService(),
            new ContractScheduleService(Database.UnitOfWork),
            new PaymentFinancialCollectionEvaluator(Database.Context));

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}
