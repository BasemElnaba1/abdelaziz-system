using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Cheques;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.Report;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.Payment;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Cheques;

public sealed class ReturnedChequeSettlementTests
{
    [Fact]
    public async Task MarkReturned_RecordsReasonCategoryBounceFeeNotesAndProof_WithoutCreditingBankAccount()
    {
        await using var scenario = await ReturnedScenario.CreateSubmittedAsync();
        var proofFile = CreateFormFile("return-proof.pdf", "application/pdf", "bounced-advice");

        var workflow = scenario.ChequeService.GetWorkflow(
            scenario.ChequeId, ChequeWorkflowOperation.Return, ReturnedScenario.ReturnDate)!;
        workflow.OperationDate = ReturnedScenario.ReturnDate;
        workflow.ReturnReasonCategory = ChequeReturnReasons.InsufficientFunds;
        workflow.BounceFee = 50m;
        workflow.ReturnNotes = "Customer notified by phone.";
        workflow.ProofAttachment = proofFile;

        var result = scenario.ChequeService.MarkReturned(workflow);
        Assert.True(result.Succeeded, result.Error);

        scenario.ClearTracking();
        var cheque = await scenario.Cheque();
        Assert.Equal(ChequeStatus.Returned, cheque.Status);
        Assert.Equal(ReturnedScenario.ReturnDate, cheque.ReturnedDate);
        Assert.Equal(ChequeReturnReasons.InsufficientFunds, cheque.ReturnReason);
        Assert.Equal(50m, cheque.BounceFee);
        Assert.Equal("Customer notified by phone.", cheque.ReturnNotes);
        Assert.Equal(1, cheque.DepositAttemptCount);
        Assert.False(string.IsNullOrWhiteSpace(cheque.ReturnProofAtt));

        var payment = await scenario.Payment();
        Assert.Equal(State.BouncePayment, payment.State);
        Assert.Equal(ReturnedScenario.InitialBalance, await scenario.BankBalance(scenario.BankAccountId));
        Assert.Equal(ReturnedScenario.InitialCashBalance, await scenario.BankBalance(scenario.CashAccountId));

        var evaluator = new PaymentFinancialCollectionEvaluator(scenario.Database.Context);
        var evaluated = (await evaluator.EvaluateManyAsync([scenario.PaymentId]))[scenario.PaymentId];
        Assert.Equal(FinancialCollectionStatus.Returned, evaluated.Status);

        var queried = await PaymentCollectionQuery.Build(scenario.Database.Context)
            .SingleAsync(row => row.PaymentId == scenario.PaymentId);
        Assert.Equal(FinancialCollectionStatus.Returned, queried.Status);

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context).EvaluateAllAsync();
        Assert.All(integrity, row => Assert.Equal(BankAccountLedgerIntegrityStatus.Healthy, row.Status));
    }

    [Fact]
    public async Task SettleReturned_PartialCashAndPartialBankTransfer_TracksRemainingBalanceAndSettlesToCollected()
    {
        await using var scenario = await ReturnedScenario.CreateReturnedAsync(bounceFee: 50m);

        var form1 = scenario.ChequeService.GetSettleReturned(scenario.ChequeId, ReturnedScenario.SettlementDate)!;
        Assert.Equal(1_000m, form1.OriginalAmount);
        Assert.Equal(50m, form1.BounceFee);
        Assert.Equal(1_050m, form1.TotalDue);
        Assert.Equal(0m, form1.TotalSettled);
        Assert.Equal(1_050m, form1.RemainingBalance);
        Assert.Equal(scenario.CashAccountId, form1.DefaultCashAccountId);
        Assert.True(form1.CanRedeposit);

        form1.Method = ChequeSettlementMethod.Cash;
        form1.Amount = 400m;
        form1.PaymentDate = ReturnedScenario.SettlementDate;
        form1.TargetBankAccountId = scenario.CashAccountId;
        form1.ReceiptNumber = "RCPT-2026-001";
        form1.Notes = "Partial cash payment at front desk";

        var partialCash = scenario.ChequeService.SettleReturned(form1);
        Assert.True(partialCash.Succeeded, partialCash.Error);

        scenario.ClearTracking();
        var afterPartial = scenario.ChequeService.Get(scenario.ChequeId)!;
        Assert.Equal(ChequeStatus.Returned, afterPartial.Status);
        Assert.Equal(400m, afterPartial.TotalSettled);
        Assert.Equal(650m, afterPartial.RemainingBalance);
        Assert.Equal(650m, afterPartial.AvailableToAllocate);
        Assert.True(afterPartial.CanSettleReturned);
        Assert.Equal(State.BouncePayment, (await scenario.Payment()).State);
        Assert.Equal(ReturnedScenario.InitialCashBalance + 400m, await scenario.BankBalance(scenario.CashAccountId));

        var partialEval = (await new PaymentFinancialCollectionEvaluator(scenario.Database.Context)
            .EvaluateManyAsync([scenario.PaymentId]))[scenario.PaymentId];
        Assert.Equal(FinancialCollectionStatus.Returned, partialEval.Status);

        var form2 = scenario.ChequeService.GetSettleReturned(scenario.ChequeId, ReturnedScenario.SettlementDate.AddDays(1))!;
        Assert.False(form2.CanRedeposit);
        Assert.Equal(650m, form2.RemainingBalance);
        form2.Method = ChequeSettlementMethod.BankTransfer;
        form2.Amount = 650m;
        form2.PaymentDate = ReturnedScenario.SettlementDate.AddDays(1);
        form2.TargetBankAccountId = scenario.BankAccountId;
        form2.TransferReference = "FT-2026-8891";
        form2.Notes = "Remaining balance + bounce fee wire";

        var fullSettlement = scenario.ChequeService.SettleReturned(form2);
        Assert.True(fullSettlement.Succeeded, fullSettlement.Error);

        scenario.ClearTracking();
        var settledCheque = await scenario.Cheque();
        Assert.Equal(ChequeStatus.Settled, settledCheque.Status);
        Assert.Equal(State.ClearPayment, (await scenario.Payment()).State);
        Assert.Equal(ReturnedScenario.InitialBalance + 650m, await scenario.BankBalance(scenario.BankAccountId));
        Assert.Equal(ReturnedScenario.InitialCashBalance + 400m, await scenario.BankBalance(scenario.CashAccountId));

        var details = scenario.ChequeService.Get(scenario.ChequeId)!;
        Assert.Equal(1_050m, details.TotalSettled);
        Assert.Equal(0m, details.RemainingBalance);
        Assert.Equal(2, details.Settlements.Count);

        var evaluator = new PaymentFinancialCollectionEvaluator(scenario.Database.Context);
        var evaluated = (await evaluator.EvaluateManyAsync([scenario.PaymentId]))[scenario.PaymentId];
        Assert.Equal(FinancialCollectionStatus.Collected, evaluated.Status);
        Assert.Equal(ReturnedScenario.SettlementDate.AddDays(1), evaluated.CollectionDate);

        var queried = await PaymentCollectionQuery.Build(scenario.Database.Context)
            .SingleAsync(row => row.PaymentId == scenario.PaymentId);
        Assert.Equal(FinancialCollectionStatus.Collected, queried.Status);
        Assert.Equal(ReturnedScenario.SettlementDate.AddDays(1), queried.CollectionDate);

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context).EvaluateAllAsync();
        Assert.All(integrity, row => Assert.Equal(BankAccountLedgerIntegrityStatus.Healthy, row.Status));
    }

    [Fact]
    public async Task SettleReturned_OverSettlementAmount_IsRejectedWithoutLedgerPosting()
    {
        await using var scenario = await ReturnedScenario.CreateReturnedAsync(bounceFee: 50m);
        var form = scenario.ChequeService.GetSettleReturned(scenario.ChequeId, ReturnedScenario.SettlementDate)!;
        form.Method = ChequeSettlementMethod.BankTransfer;
        form.Amount = 1_100m;
        form.PaymentDate = ReturnedScenario.SettlementDate;
        form.TargetBankAccountId = scenario.BankAccountId;
        form.TransferReference = "FT-OVER";

        var result = scenario.ChequeService.SettleReturned(form);

        Assert.Equal(ChequeOperationStatus.ValidationFailed, result.Status);
        Assert.Contains("exceeds", result.Error, StringComparison.OrdinalIgnoreCase);
        scenario.ClearTracking();
        Assert.Equal(ChequeStatus.Returned, (await scenario.Cheque()).Status);
        Assert.Equal(ReturnedScenario.InitialBalance, await scenario.BankBalance(scenario.BankAccountId));
        Assert.Empty(await scenario.Database.Context.ChequeSettlements.ToListAsync());
    }

    [Fact]
    public async Task SettleReturned_ReplacementCheque_FollowsDepositAndClearanceFlowAndSettlesOriginalCheque()
    {
        await using var scenario = await ReturnedScenario.CreateReturnedAsync(bounceFee: 0m);
        var form = scenario.ChequeService.GetSettleReturned(scenario.ChequeId, ReturnedScenario.SettlementDate)!;
        form.Method = ChequeSettlementMethod.ReplacementCheque;
        form.Amount = 1_000m;
        form.PaymentDate = ReturnedScenario.SettlementDate;
        form.ReplacementChequeNo = "REP-9001";
        form.ReplacementBankName = "Replacement Bank";
        form.ReplacementDueDate = ReturnedScenario.SettlementDate.AddDays(5);

        var created = scenario.ChequeService.SettleReturned(form);
        Assert.True(created.Succeeded, created.Error);

        scenario.ClearTracking();
        var originalDetails = scenario.ChequeService.Get(scenario.ChequeId)!;
        Assert.Equal(ChequeStatus.Returned, originalDetails.Status);
        Assert.Equal(0m, originalDetails.TotalSettled);
        Assert.Equal(1_000m, originalDetails.PendingReplacementTotal);
        Assert.Equal(0m, originalDetails.AvailableToAllocate);
        Assert.Single(originalDetails.ReplacementCheques);
        Assert.Equal(ReturnedScenario.InitialBalance, await scenario.BankBalance(scenario.BankAccountId));

        var replacementId = originalDetails.ReplacementCheques[0].Id;
        var replacement = await scenario.Database.Context.Cheques.AsNoTracking()
            .SingleAsync(c => c.Id == replacementId);
        Assert.Equal(scenario.ChequeId, replacement.OriginalChequeId);
        Assert.Equal(ChequeStatus.Received, replacement.Status);

        var relatedToReplacement = scenario.ChequeService.Get(replacementId)!.RelatedRecords;
        Assert.NotEmpty(relatedToReplacement);
        Assert.Equal(ReturnedScenario.SettlementDate.AddDays(5), relatedToReplacement[0].DueDate);

        var batchResult = scenario.ChequeService.CreateBankBatch(new CreateChequeBankBatchViewModel
        {
            ChequeIds = [replacementId],
            ChequeVersions = new Dictionary<int, Guid> { [replacementId] = replacement.Version },
            BankAccountId = scenario.BankAccountId,
            SubmissionDate = ReturnedScenario.SettlementDate.AddDays(1)
        });
        Assert.True(batchResult.Succeeded, batchResult.Error);

        scenario.ClearTracking();
        var withdrawWorkflow = scenario.ChequeService.GetWorkflow(
            replacementId, ChequeWorkflowOperation.Withdraw, ReturnedScenario.SettlementDate.AddDays(6))!;
        withdrawWorkflow.OperationDate = ReturnedScenario.SettlementDate.AddDays(6);
        var cleared = scenario.ChequeService.MarkWithdrawn(withdrawWorkflow);
        Assert.True(cleared.Succeeded, cleared.Error);

        scenario.ClearTracking();
        var clearedReplacement = await scenario.Database.Context.Cheques.AsNoTracking()
            .SingleAsync(c => c.Id == replacementId);
        Assert.Equal(ChequeStatus.Withdrawn, clearedReplacement.Status);

        var settledOriginal = await scenario.Cheque();
        Assert.Equal(ChequeStatus.Settled, settledOriginal.Status);
        Assert.Equal(State.ClearPayment, (await scenario.Payment()).State);
        Assert.Equal(ReturnedScenario.InitialBalance + 1_000m, await scenario.BankBalance(scenario.BankAccountId));

        var settlement = await scenario.Database.Context.ChequeSettlements.AsNoTracking()
            .SingleAsync(s => s.ReplacementChequeId == replacementId);
        Assert.Equal(ChequeSettlementStatus.Cleared, settlement.Status);

        var evaluator = new PaymentFinancialCollectionEvaluator(scenario.Database.Context);
        Assert.Equal(
            FinancialCollectionStatus.Collected,
            (await evaluator.EvaluateManyAsync([scenario.PaymentId]))[scenario.PaymentId].Status);

        var queried = await PaymentCollectionQuery.Build(scenario.Database.Context)
            .SingleAsync(row => row.PaymentId == scenario.PaymentId);
        Assert.Equal(FinancialCollectionStatus.Collected, queried.Status);

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context).EvaluateAllAsync();
        Assert.All(integrity, row => Assert.Equal(BankAccountLedgerIntegrityStatus.Healthy, row.Status));
    }

    [Fact]
    public async Task SettleReturned_ReplacementChequeBounces_ReleasesAllocationOnOriginalCheque()
    {
        await using var scenario = await ReturnedScenario.CreateReturnedAsync(bounceFee: 0m);
        var form = scenario.ChequeService.GetSettleReturned(scenario.ChequeId, ReturnedScenario.SettlementDate)!;
        form.Method = ChequeSettlementMethod.ReplacementCheque;
        form.Amount = 1_000m;
        form.PaymentDate = ReturnedScenario.SettlementDate;
        form.ReplacementChequeNo = "REP-BOUNCE";
        form.ReplacementBankName = "Replacement Bank";
        form.ReplacementDueDate = ReturnedScenario.SettlementDate.AddDays(2);
        Assert.True(scenario.ChequeService.SettleReturned(form).Succeeded);

        scenario.ClearTracking();
        var replacement = await scenario.Database.Context.Cheques.AsNoTracking()
            .SingleAsync(c => c.OriginalChequeId == scenario.ChequeId);
        Assert.True(scenario.ChequeService.CreateBankBatch(new CreateChequeBankBatchViewModel
        {
            ChequeIds = [replacement.Id],
            ChequeVersions = new Dictionary<int, Guid> { [replacement.Id] = replacement.Version },
            BankAccountId = scenario.BankAccountId,
            SubmissionDate = ReturnedScenario.SettlementDate.AddDays(1)
        }).Succeeded);

        scenario.ClearTracking();
        var returnWorkflow = scenario.ChequeService.GetWorkflow(
            replacement.Id, ChequeWorkflowOperation.Return, ReturnedScenario.SettlementDate.AddDays(3))!;
        returnWorkflow.OperationDate = ReturnedScenario.SettlementDate.AddDays(3);
        returnWorkflow.ReturnReasonCategory = ChequeReturnReasons.AccountClosed;
        Assert.True(scenario.ChequeService.MarkReturned(returnWorkflow).Succeeded);

        scenario.ClearTracking();
        var originalDetails = scenario.ChequeService.Get(scenario.ChequeId)!;
        Assert.Equal(ChequeStatus.Returned, originalDetails.Status);
        Assert.Equal(0m, originalDetails.PendingReplacementTotal);
        Assert.Equal(1_000m, originalDetails.AvailableToAllocate);
        Assert.Single(originalDetails.Settlements);
        Assert.Equal(ChequeSettlementStatus.Failed, originalDetails.Settlements[0].Status);
        Assert.Equal(ReturnedScenario.InitialBalance, await scenario.BankBalance(scenario.BankAccountId));
    }

    [Fact]
    public async Task SettleReturned_RedepositSameCheque_MovesToSentToBankIncrementsAttemptAndPreservesReturnHistory()
    {
        await using var scenario = await ReturnedScenario.CreateReturnedAsync(bounceFee: 0m);
        var form = scenario.ChequeService.GetSettleReturned(scenario.ChequeId, ReturnedScenario.SettlementDate)!;
        form.Method = ChequeSettlementMethod.Redeposit;
        form.PaymentDate = ReturnedScenario.SettlementDate;

        var redeposited = scenario.ChequeService.SettleReturned(form);
        Assert.True(redeposited.Succeeded, redeposited.Error);

        scenario.ClearTracking();
        var cheque = await scenario.Cheque();
        Assert.Equal(ChequeStatus.SentToBank, cheque.Status);
        Assert.Equal(2, cheque.DepositAttemptCount);
        Assert.Equal(ReturnedScenario.ReturnDate, cheque.ReturnedDate);
        Assert.Equal(ChequeReturnReasons.InsufficientFunds, cheque.ReturnReason);
        Assert.Equal(State.PendingPayment, (await scenario.Payment()).State);
        Assert.Equal(ReturnedScenario.InitialBalance, await scenario.BankBalance(scenario.BankAccountId));

        var evaluator = new PaymentFinancialCollectionEvaluator(scenario.Database.Context);
        Assert.Equal(
            FinancialCollectionStatus.AwaitingChequeClearance,
            (await evaluator.EvaluateManyAsync([scenario.PaymentId]))[scenario.PaymentId].Status);

        var clearWorkflow = scenario.ChequeService.GetWorkflow(
            scenario.ChequeId, ChequeWorkflowOperation.Withdraw, ReturnedScenario.SettlementDate.AddDays(3))!;
        clearWorkflow.OperationDate = ReturnedScenario.SettlementDate.AddDays(3);
        var cleared = scenario.ChequeService.MarkWithdrawn(clearWorkflow);
        Assert.True(cleared.Succeeded, cleared.Error);

        scenario.ClearTracking();
        Assert.Equal(ChequeStatus.Withdrawn, (await scenario.Cheque()).Status);
        Assert.Equal(State.ClearPayment, (await scenario.Payment()).State);
        Assert.Equal(ReturnedScenario.InitialBalance + 1_000m, await scenario.BankBalance(scenario.BankAccountId));

        var redepositSettlement = await scenario.Database.Context.ChequeSettlements.AsNoTracking()
            .SingleAsync(s => s.ChequeId == scenario.ChequeId);
        Assert.Equal(ChequeSettlementStatus.Cleared, redepositSettlement.Status);
        Assert.Equal(FinancialCollectionStatus.Collected,
            (await evaluator.EvaluateManyAsync([scenario.PaymentId]))[scenario.PaymentId].Status);

        var integrity = await new BankAccountLedgerIntegrityService(scenario.Database.Context).EvaluateAllAsync();
        Assert.All(integrity, row => Assert.Equal(BankAccountLedgerIntegrityStatus.Healthy, row.Status));
    }

    [Fact]
    public async Task SettleReturned_ReportsExcludeReturnedAndIncludeSettled()
    {
        await using var scenario = await ReturnedScenario.CreateReturnedAsync(bounceFee: 50m);
        var evaluator = new PaymentFinancialCollectionEvaluator(scenario.Database.Context);

        var beforeSettlement = (await evaluator.EvaluateManyAsync([scenario.PaymentId]))[scenario.PaymentId];
        Assert.Equal(FinancialCollectionStatus.Returned, beforeSettlement.Status);
        Assert.Null(beforeSettlement.CollectionDate);

        var form = scenario.ChequeService.GetSettleReturned(scenario.ChequeId, ReturnedScenario.SettlementDate)!;
        form.Method = ChequeSettlementMethod.BankTransfer;
        form.Amount = 1_050m;
        form.PaymentDate = ReturnedScenario.SettlementDate;
        form.TargetBankAccountId = scenario.BankAccountId;
        form.TransferReference = "FT-REPORT-01";
        Assert.True(scenario.ChequeService.SettleReturned(form).Succeeded);

        scenario.ClearTracking();
        var afterSettlement = (await evaluator.EvaluateManyAsync([scenario.PaymentId]))[scenario.PaymentId];
        Assert.Equal(FinancialCollectionStatus.Collected, afterSettlement.Status);
        Assert.Equal(ReturnedScenario.SettlementDate, afterSettlement.CollectionDate);

        var queryRow = await PaymentCollectionQuery.Build(scenario.Database.Context)
            .SingleAsync(row => row.PaymentId == scenario.PaymentId);
        Assert.Equal(FinancialCollectionStatus.Collected, queryRow.Status);
        Assert.Equal(ReturnedScenario.SettlementDate, queryRow.CollectionDate);
    }

    private static IFormFile CreateFormFile(string fileName, string contentType, string content)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(content);
        var stream = new MemoryStream(bytes);
        return new FormFile(stream, 0, bytes.Length, "ProofAttachment", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    private sealed class ReturnedScenario : IAsyncDisposable
    {
        public const decimal InitialBalance = 10_000m;
        public const decimal InitialCashBalance = 2_000m;
        public static readonly DateTime DueDate = new(2026, 8, 15);
        public static readonly DateTime ReceivedDate = new(2026, 8, 1);
        public static readonly DateTime SubmissionDate = new(2026, 8, 16);
        public static readonly DateTime ReturnDate = new(2026, 8, 20);
        public static readonly DateTime SettlementDate = new(2026, 8, 25);

        private ReturnedScenario(
            SqliteTestDatabase database,
            int bankAccountId,
            int cashAccountId,
            int contractId,
            int paymentId,
            int chequeId)
        {
            Database = database;
            BankAccountId = bankAccountId;
            CashAccountId = cashAccountId;
            ContractId = contractId;
            PaymentId = paymentId;
            ChequeId = chequeId;
            ChequeService = new ChequeManagerService(
                Database.UnitOfWork,
                new FixedCurrentUser(),
                new BankAccountSelectionService(Database.Context),
                new FakeFileStorageService());
        }

        public SqliteTestDatabase Database { get; }
        public int BankAccountId { get; }
        public int CashAccountId { get; }
        public int ContractId { get; }
        public int PaymentId { get; }
        public int ChequeId { get; }
        public ChequeManagerService ChequeService { get; }

        public static async Task<ReturnedScenario> CreateSubmittedAsync()
        {
            var database = await SqliteTestDatabase.CreateAsync();
            await TestDataBuilder.SeedAuditUserAsync(database.Context);

            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Returned Owner");
            database.Context.Owners.Add(owner);
            await database.Context.SaveChangesAsync();

            var bankAccount = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Main Project Bank Account",
                AccountValue = InitialBalance
            });
            var cashAccount = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Cash / Office Account",
                AccountValue = InitialCashBalance
            });
            database.Context.BankAccounts.AddRange(bankAccount, cashAccount);
            await database.Context.SaveChangesAsync();

            var project = TestDataBuilder.Project("Returned Project");
            project.OwnerId = owner.Id;
            project.BankAccountsId = bankAccount.Id;
            var tenant = TestDataBuilder.Tenant("returned-tenant");
            var deposit = TestDataBuilder.Deposit();
            database.Context.AddRange(project, tenant, deposit);
            await database.Context.SaveChangesAsync();

            var unit = TestDataBuilder.Unit(project.Id, "RET-101", UnitState.Occupied);
            database.Context.Units.Add(unit);
            await database.Context.SaveChangesAsync();

            var contract = TestDataBuilder.Contract(
                unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 8, 1), new DateTime(2027, 7, 31));
            contract.TypeOfPayment = TypeOfPayment.Cheque;
            database.Context.Contracts.Add(contract);
            await database.Context.SaveChangesAsync();

            var payment = TestDataBuilder.Payment(
                contract.Id, 1_000m, DueDate, State.PendingPayment);
            payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
            payment.TypeOfPayment = TypeOfPayment.Cheque;
            payment.Cash = null!;
            payment.CashId = null;
            database.Context.Payments.Add(payment);
            await database.Context.SaveChangesAsync();

            var recorder = new PaymentRecordingService(
                database.UnitOfWork,
                new FakeFileStorageService(),
                new FixedCurrentUser(),
                NullLogger<PaymentRecordingService>.Instance);
            var recorded = recorder.Record(new ViewPaymentViewModel
            {
                Id = payment.Id,
                Version = payment.Version,
                Amount = 1_000m,
                TypeOfPayment = TypeOfPayment.Cheque,
                Chqeue = new ViewChequeViewModel
                {
                    Amount = 1_000m,
                    ReceivedDate = ReceivedDate,
                    BankName = "Emirates NBD",
                    ChequeNo = "CHQ-RET-001"
                }
            });
            Assert.True(recorded.Succeeded);

            database.Context.ChangeTracker.Clear();
            var savedPayment = await database.Context.Payments.AsNoTracking()
                .SingleAsync(p => p.Id == payment.Id);
            var chequeId = savedPayment.ChqeueId!.Value;
            var cheque = await database.Context.Cheques.AsNoTracking()
                .SingleAsync(c => c.Id == chequeId);

            var scenario = new ReturnedScenario(
                database, bankAccount.Id, cashAccount.Id, contract.Id, payment.Id, chequeId);

            var batch = scenario.ChequeService.CreateBankBatch(new CreateChequeBankBatchViewModel
            {
                ChequeIds = [chequeId],
                ChequeVersions = new Dictionary<int, Guid> { [chequeId] = cheque.Version },
                BankAccountId = bankAccount.Id,
                SubmissionDate = SubmissionDate
            });
            Assert.True(batch.Succeeded, batch.Error);
            scenario.ClearTracking();
            return scenario;
        }

        public static async Task<ReturnedScenario> CreateReturnedAsync(decimal bounceFee)
        {
            var scenario = await CreateSubmittedAsync();
            var workflow = scenario.ChequeService.GetWorkflow(
                scenario.ChequeId, ChequeWorkflowOperation.Return, ReturnDate)!;
            workflow.OperationDate = ReturnDate;
            workflow.ReturnReasonCategory = ChequeReturnReasons.InsufficientFunds;
            workflow.BounceFee = bounceFee;
            workflow.ReturnNotes = "Initial bounce for settlement test";
            var returned = scenario.ChequeService.MarkReturned(workflow);
            Assert.True(returned.Succeeded, returned.Error);
            scenario.ClearTracking();
            return scenario;
        }

        public Task<Payment> Payment() =>
            Database.Context.Payments.AsNoTracking().SingleAsync(item => item.Id == PaymentId);

        public Task<Cheque> Cheque() =>
            Database.Context.Cheques.AsNoTracking().SingleAsync(item => item.Id == ChequeId);

        public async Task<decimal> BankBalance(int accountId) =>
            (await Database.Context.BankAccounts.AsNoTracking().SingleAsync(item => item.Id == accountId)).AccountValue;

        public void ClearTracking() => Database.Context.ChangeTracker.Clear();

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}

