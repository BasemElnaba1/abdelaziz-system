using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Dashboard;
using HossamFullAuth.Services.Owner;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Tests.Integration.Payments;

public sealed class OperationalFinancialConsumersTests
{
    [Fact]
    public async Task Dashboard_UsesOnlyCollectedEvidence_AndAuthoritativeCollectionDate()
    {
        await using var scenario = await FinancialConsumerScenario.CreateAsync();
        var evaluator = scenario.CountingEvaluator();
        var dashboard = new DashboardManagerService(scenario.Database.UnitOfWork, evaluator);

        var page = await dashboard.GetDashboardAsync("Finance", FinancialConsumerScenario.AsOfDate);

        Assert.Equal("AED 600.00", page.Stats.Single(card => card.Title == "Monthly Revenue").Value);
        Assert.Equal(600m, page.Revenue.Single(point => point.Month == "Aug").RawAmount);
        Assert.DoesNotContain(page.Revenue, point => point.Month == "Jan" && point.RawAmount > 0);
        Assert.Equal(1, evaluator.BatchCalls);
        Assert.True(evaluator.LargestBatch > 1);
    }

    [Fact]
    public async Task PaymentSummaryAndReceipts_UseDerivedFinancialStatuses()
    {
        await using var scenario = await FinancialConsumerScenario.CreateAsync();
        var evaluator = scenario.CountingEvaluator();
        var manager = scenario.PaymentManager(evaluator);

        var page = await manager.GetPaymentIndexPageAsync(FinancialConsumerScenario.AsOfDate);

        Assert.Equal(600m, page.Summary.CollectedThisMonth);
        Assert.Equal(2_200m, page.Summary.Outstanding);
        Assert.Equal(2, page.Summary.AwaitingChequeClearance);
        Assert.Equal(1, page.Summary.Overdue);
        Assert.Equal(1, page.Summary.Returned);
        Assert.Equal(2, page.Summary.RequiresReview);
        Assert.Equal(1, evaluator.BatchCalls);

        foreach (var paymentId in scenario.CollectedPaymentIds)
            Assert.True((await manager.GetPaymentDetailsAsync(paymentId, FinancialConsumerScenario.AsOfDate))!
                .Presentation.CanViewReceipt);

        foreach (var paymentId in scenario.NonCollectedPaymentIds)
            Assert.False((await manager.GetPaymentDetailsAsync(paymentId, FinancialConsumerScenario.AsOfDate))!
                .Presentation.CanViewReceipt);
    }

    [Fact]
    public async Task OwnerIncome_UsesCollectedPaymentsOnly_AndPreservesOwnershipSplit()
    {
        await using var scenario = await FinancialConsumerScenario.CreateAsync();
        var evaluator = scenario.CountingEvaluator();
        var service = new OwnerIncomeService(scenario.Database.UnitOfWork, evaluator);

        var portfolio = await service.GetOwnerIncomeAsync(scenario.OwnerUserId);

        Assert.Equal(3, portfolio.Payments.Count);
        Assert.Equal(360m, portfolio.TotalOwnerIncomeShare);
        Assert.All(portfolio.Payments, payment => Assert.Equal(60m, payment.OwnershipPercentage));
        Assert.Equal(new DateTime(2026, 8, 5),
            portfolio.Payments.Single(payment => payment.PaymentId == scenario.CollectedPaymentIds[0]).CollectionDate);
        Assert.Equal(new DateTime(2026, 8, 6),
            portfolio.Payments.Single(payment => payment.PaymentId == scenario.CollectedPaymentIds[1]).CollectionDate);
        Assert.Equal(new DateTime(2026, 8, 7),
            portfolio.Payments.Single(payment => payment.PaymentId == scenario.CollectedPaymentIds[2]).CollectionDate);
        Assert.DoesNotContain(portfolio.Payments,
            payment => payment.CollectionDate is { Month: 1 or 2 or 3 });
        Assert.Equal(1, evaluator.BatchCalls);
        Assert.True(evaluator.LargestBatch > 1);
    }

    [Fact]
    public async Task SecurityDeposit_DoesNotIncreaseDashboardRevenueOrOwnerIncome()
    {
        await using var scenario = await FinancialConsumerScenario.CreateAsync();
        var heldDeposit = await scenario.Database.Context.ChequeWithOutDates.SingleAsync();
        heldDeposit.Amount = 50_000m;
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();
        var evaluator = new PaymentFinancialCollectionEvaluator(scenario.Database.Context);

        var dashboard = await new DashboardManagerService(scenario.Database.UnitOfWork, evaluator)
            .GetDashboardAsync("Finance", FinancialConsumerScenario.AsOfDate);
        var ownerIncome = await new OwnerIncomeService(scenario.Database.UnitOfWork, evaluator)
            .GetOwnerIncomeAsync(scenario.OwnerUserId);

        Assert.Equal("AED 600.00",
            dashboard.Stats.Single(card => card.Title == "Monthly Revenue").Value);
        Assert.Equal(600m, dashboard.Revenue.Single(point => point.Month == "Aug").RawAmount);
        Assert.Equal(360m, ownerIncome.TotalOwnerIncomeShare);
        Assert.DoesNotContain(ownerIncome.Payments, payment => payment.OwnerIncomeShare == heldDeposit.Amount);
        Assert.Equal(50_000m, await scenario.Database.Context.ChequeWithOutDates
            .Select(item => item.Amount).SingleAsync());
    }

    [Fact]
    public async Task OwnerIncome_CollectedTransferWithUnknownDate_IsNotAssignedTheDueDate()
    {
        await using var scenario = await FinancialConsumerScenario.CreateAsync();
        var transferPaymentId = scenario.CollectedPaymentIds[1];
        var transfer = await scenario.Database.Context.Payments
            .Where(payment => payment.Id == transferPaymentId)
            .Select(payment => payment.Transfer!)
            .SingleAsync();
        transfer.DateOfCollect = null;
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();

        var portfolio = await new OwnerIncomeService(
                scenario.Database.UnitOfWork,
                new PaymentFinancialCollectionEvaluator(scenario.Database.Context))
            .GetOwnerIncomeAsync(scenario.OwnerUserId);

        var unknown = portfolio.Payments.Single(payment => payment.PaymentId == transferPaymentId);
        Assert.Null(unknown.CollectionDate);
        Assert.Equal(1, portfolio.UnknownCollectionDateCount);
        Assert.Equal(120m, portfolio.UnknownCollectionDateOwnerIncomeShare);
        Assert.Equal(360m, portfolio.TotalOwnerIncomeShare);
    }

    [Fact]
    public async Task ContractFinancialChecks_RequireEveryDueObligationToBeCollected()
    {
        await using var scenario = await FinancialConsumerScenario.CreateAsync();
        var evaluator = scenario.CountingEvaluator();
        var service = scenario.ContractManager(evaluator);

        Assert.True(await service.ArePaymentsDueThroughCollectedAsync(
            scenario.MainContractId, new DateTime(2026, 3, 31)));
        Assert.False(await service.ArePaymentsDueThroughCollectedAsync(
            scenario.MainContractId, new DateTime(2026, 4, 30)));
        Assert.False(await service.AreAllPaymentsCollectedAsync(scenario.MainContractId));

        foreach (var status in new[]
                 {
                     FinancialCase.Outstanding,
                     FinancialCase.Received,
                     FinancialCase.SentToBank,
                     FinancialCase.Returned,
                     FinancialCase.LegacySentToBank
                 })
        {
            var contractId = await scenario.CreateSinglePaymentContractAsync(status);
            Assert.False(await service.AreAllPaymentsCollectedAsync(contractId));
        }

        var clearedContractId = await scenario.CreateSinglePaymentContractAsync(FinancialCase.Withdrawn);
        Assert.True(await service.AreAllPaymentsCollectedAsync(clearedContractId));
        Assert.Equal(9, evaluator.BatchCalls);
    }

    [Fact]
    public async Task OperationalReads_DoNotMutateFinancialRecords()
    {
        await using var scenario = await FinancialConsumerScenario.CreateAsync();
        var before = await scenario.SnapshotAsync();
        var evaluator = scenario.CountingEvaluator();

        await new DashboardManagerService(scenario.Database.UnitOfWork, evaluator)
            .GetDashboardAsync("Finance", FinancialConsumerScenario.AsOfDate);
        await scenario.PaymentManager(evaluator).GetPaymentIndexPageAsync(FinancialConsumerScenario.AsOfDate);
        await new OwnerIncomeService(scenario.Database.UnitOfWork, evaluator)
            .GetOwnerIncomeAsync(scenario.OwnerUserId);
        await scenario.ContractManager(evaluator).AreAllPaymentsCollectedAsync(scenario.MainContractId);

        scenario.Database.Context.ChangeTracker.Clear();
        Assert.Equal(before, await scenario.SnapshotAsync());
    }

    private enum FinancialCase
    {
        Cash,
        Transfer,
        Outstanding,
        Received,
        SentToBank,
        Withdrawn,
        Returned,
        LegacyReceived,
        LegacySentToBank
    }

    private sealed class FinancialConsumerScenario : IAsyncDisposable
    {
        public static readonly DateTime AsOfDate = new(2026, 8, 20);
        private int _sequence = 100;

        private FinancialConsumerScenario(
            SqliteTestDatabase database,
            string ownerUserId,
            int unitId,
            int tenantId,
            int accountId,
            int batchId,
            int mainContractId,
            IReadOnlyList<int> collectedPaymentIds,
            IReadOnlyList<int> nonCollectedPaymentIds)
        {
            Database = database;
            OwnerUserId = ownerUserId;
            UnitId = unitId;
            TenantId = tenantId;
            AccountId = accountId;
            BatchId = batchId;
            MainContractId = mainContractId;
            CollectedPaymentIds = collectedPaymentIds;
            NonCollectedPaymentIds = nonCollectedPaymentIds;
        }

        public SqliteTestDatabase Database { get; }
        public string OwnerUserId { get; }
        public int UnitId { get; }
        public int TenantId { get; }
        public int AccountId { get; }
        public int BatchId { get; }
        public int MainContractId { get; }
        public IReadOnlyList<int> CollectedPaymentIds { get; }
        public IReadOnlyList<int> NonCollectedPaymentIds { get; }

        public static async Task<FinancialConsumerScenario> CreateAsync()
        {
            var database = await SqliteTestDatabase.CreateAsync();
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var ownerUser = TestDataBuilder.User("financial-owner", "financial-owner@example.test");
            database.Context.Users.Add(ownerUser);
            await database.Context.SaveChangesAsync();

            var owner = TestDataBuilder.Owner(ownerUser.Id, "Financial Owner");
            var project = TestDataBuilder.Project("Financial Project");
            var tenant = TestDataBuilder.Tenant("financial");
            var deposit = TestDataBuilder.Deposit();
            database.Context.AddRange(owner, project, tenant, deposit);
            await database.Context.SaveChangesAsync();
            project.OwnerId = owner.Id;
            database.Context.ProjectOwners.Add(new ProjectOwner
            {
                ProjectId = project.Id,
                OwnerId = owner.Id,
                OwnershipPercentage = 60m
            });
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Financial Account",
                AccountValue = 10_000m,
            });
            database.Context.BankAccounts.Add(account);
            await database.Context.SaveChangesAsync();
            project.BankAccountsId = account.Id;

            var unit = TestDataBuilder.Unit(project.Id, "FIN-1", UnitState.Occupied);
            database.Context.Units.Add(unit);
            await database.Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(
                unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            database.Context.Contracts.Add(contract);
            var batch = TestDataBuilder.Audit(new ChequeBankBatch
            {
                BatchNumber = "FIN-BATCH",
                SubmissionDate = new DateTime(2026, 8, 4),
                BankAccountsId = account.Id,
                Notes = string.Empty,
                BankReceiptReference = string.Empty,
                BankReceiptAttachment = string.Empty
            });
            database.Context.ChequeBankBatches.Add(batch);
            await database.Context.SaveChangesAsync();

            var scenario = new FinancialConsumerScenario(
                database, ownerUser.Id, unit.Id, tenant.Id, account.Id, batch.Id, contract.Id, [], []);
            var cases = new[]
            {
                (FinancialCase.Cash, 100m, new DateTime(2026, 1, 10)),
                (FinancialCase.Transfer, 200m, new DateTime(2026, 2, 10)),
                (FinancialCase.Withdrawn, 300m, new DateTime(2026, 3, 10)),
                (FinancialCase.Outstanding, 400m, new DateTime(2026, 4, 10)),
                (FinancialCase.Received, 500m, new DateTime(2026, 5, 10)),
                (FinancialCase.SentToBank, 600m, new DateTime(2026, 6, 10)),
                (FinancialCase.Returned, 700m, new DateTime(2026, 7, 10)),
                (FinancialCase.LegacyReceived, 800m, new DateTime(2026, 8, 10)),
                (FinancialCase.LegacySentToBank, 900m, new DateTime(2026, 9, 10))
            };
            var paymentIds = new List<int>();
            foreach (var item in cases)
                paymentIds.Add((await scenario.AddPaymentAsync(contract.Id, item.Item1, item.Item2, item.Item3)).Id);

            return new FinancialConsumerScenario(
                database,
                ownerUser.Id,
                unit.Id,
                tenant.Id,
                account.Id,
                batch.Id,
                contract.Id,
                paymentIds.Take(3).ToArray(),
                paymentIds.Skip(3).ToArray())
            {
                _sequence = scenario._sequence
            };
        }

        public CountingFinancialEvaluator CountingEvaluator() =>
            new(new PaymentFinancialCollectionEvaluator(Database.Context));

        public PaymentManagerService PaymentManager(IPaymentFinancialCollectionEvaluator evaluator)
        {
            var recording = new PaymentRecordingService(
                Database.UnitOfWork,
                new FakeFileStorageService(),
                new FixedCurrentUser(),
                NullLogger<PaymentRecordingService>.Instance);
            return new PaymentManagerService(
                Database.UnitOfWork,
                new FakeFileStorageService(),
                NullLogger<PaymentManagerService>.Instance,
                new FixedCurrentUser(),
                new FakeEmailService(),
                recording,
                evaluator);
        }

        public ContractManagerService ContractManager(IPaymentFinancialCollectionEvaluator evaluator) => new(
            Database.UnitOfWork,
            new StubTaxPaymentManager(),
            new FakeFileStorageService(),
            NullLogger<ContractManagerService>.Instance,
            new FixedCurrentUser(),
            new FakeEmailService(),
            new ContractScheduleService(Database.UnitOfWork),
            evaluator);

        public async Task<int> CreateSinglePaymentContractAsync(FinancialCase financialCase)
        {
            var deposit = TestDataBuilder.Deposit();
            Database.Context.Deposits.Add(deposit);
            await Database.Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(
                UnitId, TenantId, deposit.Id,
                new DateTime(2027, 1, 1), new DateTime(2027, 12, 31));
            contract.InvoiceNo = $"FIN-{++_sequence}";
            Database.Context.Contracts.Add(contract);
            await Database.Context.SaveChangesAsync();
            await AddPaymentAsync(contract.Id, financialCase, 1_000m, new DateTime(2027, 1, 10));
            Database.Context.ChangeTracker.Clear();
            return contract.Id;
        }

        private async Task<PaymentEntity> AddPaymentAsync(
            int contractId,
            FinancialCase financialCase,
            decimal amount,
            DateTime dueDate)
        {
            var payment = TestDataBuilder.Audit(new PaymentEntity
            {
                ContractId = contractId,
                Amount = amount,
                Date = dueDate,
                ObligationPeriodStart = dueDate.Date,
                ObligationPeriodEnd = dueDate.Date,
                Type = PaymentType.RentPayment,
                TypeOfPayment = financialCase is FinancialCase.Cash
                    ? TypeOfPayment.Cash
                    : financialCase is FinancialCase.Transfer
                        ? TypeOfPayment.BankTransfer
                        : TypeOfPayment.Cheque,
                State = financialCase switch
                {
                    FinancialCase.Cash or FinancialCase.Transfer or FinancialCase.Withdrawn => State.ClearPayment,
                    FinancialCase.Returned => State.BouncePayment,
                    _ => State.PendingPayment
                },
                WorkflowGeneration = financialCase is FinancialCase.LegacyReceived or FinancialCase.LegacySentToBank
                    ? null
                    : PaymentWorkflowGeneration.V2,
                Notes = string.Empty
            });

            if (financialCase == FinancialCase.Cash)
            {
                payment.Cash = TestDataBuilder.Audit(new Cash
                {
                    Amount = amount,
                    ReceivedDate = new DateTime(2026, 8, 5),
                    BankStateAtt = string.Empty,
                    DepositRecAtt = string.Empty
                });
            }
            else if (financialCase == FinancialCase.Transfer)
            {
                payment.Transfer = TestDataBuilder.Audit(new Transfer
                {
                    Amount = amount,
                    DateOfCollect = new DateTime(2026, 8, 6),
                    TransferApprovalAtt = string.Empty,
                    BankStateAtt = string.Empty
                });
            }
            else if (financialCase != FinancialCase.Outstanding)
            {
                payment.Chqeue = Cheque(financialCase, amount, ++_sequence);
            }

            Database.Context.Payments.Add(payment);
            await Database.Context.SaveChangesAsync();
            if (financialCase == FinancialCase.Withdrawn)
            {
                Database.Context.ChequeSettlementJournals.Add(TestDataBuilder.Audit(
                    new ChequeSettlementJournal
                    {
                        PaymentId = payment.Id,
                        ChequeId = payment.ChqeueId!.Value,
                        BankAccountId = AccountId,
                        Amount = amount,
                        SettlementType = ChequeSettlementType.Clearance,
                        SettlementDate = payment.Chqeue!.DateOfCollect!.Value
                    }));
                await Database.Context.SaveChangesAsync();
            }

            return payment;
        }

        private Cheque Cheque(FinancialCase financialCase, decimal amount, int sequence)
        {
            var sent = financialCase is FinancialCase.SentToBank
                or FinancialCase.Withdrawn
                or FinancialCase.Returned
                or FinancialCase.LegacySentToBank;
            return TestDataBuilder.Audit(new Cheque
            {
                Amount = amount,
                ReceivedDate = new DateTime(2026, 8, 1),
                DateInsideAccount = sent ? new DateTime(2026, 8, 4) : null,
                DateOfCollect = financialCase == FinancialCase.Withdrawn
                    ? new DateTime(2026, 8, 7)
                    : null,
                ReturnedDate = financialCase == FinancialCase.Returned
                    ? new DateTime(2026, 8, 8)
                    : null,
                ReturnReason = financialCase == FinancialCase.Returned ? "Insufficient funds" : string.Empty,
                BankName = "Test Bank",
                ChequeNo = $"FIN-{sequence}",
                Status = financialCase switch
                {
                    FinancialCase.SentToBank or FinancialCase.LegacySentToBank => ChequeStatus.SentToBank,
                    FinancialCase.Withdrawn => ChequeStatus.Withdrawn,
                    FinancialCase.Returned => ChequeStatus.Returned,
                    _ => ChequeStatus.Received
                },
                BankAccountsId = sent ? AccountId : null,
                ChequeBankBatchId = sent ? BatchId : null,
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                BankStateAtt = string.Empty
            });
        }

        public async Task<string> SnapshotAsync()
        {
            var payments = await Database.Context.Payments.AsNoTracking()
                .OrderBy(payment => payment.Id)
                .Select(payment => $"P:{payment.Id}:{payment.State}:{payment.WorkflowGeneration}:{payment.Version}:{payment.UpdatedDate}:{payment.UpdatedByUser}")
                .ToListAsync();
            var cheques = await Database.Context.Cheques.AsNoTracking()
                .OrderBy(cheque => cheque.Id)
                .Select(cheque => $"C:{cheque.Id}:{cheque.Status}:{cheque.Version}:{cheque.UpdatedDate}:{cheque.UpdatedByUser}")
                .ToListAsync();
            var accounts = await Database.Context.BankAccounts.AsNoTracking()
                .OrderBy(account => account.Id)
                .Select(account => $"A:{account.Id}:{account.AccountValue}:{account.Version}:{account.UpdatedDate}:{account.UpdatedByUser}")
                .ToListAsync();
            var journals = await Database.Context.ChequeSettlementJournals.AsNoTracking()
                .OrderBy(journal => journal.Id)
                .Select(journal => $"J:{journal.Id}:{journal.PaymentId}:{journal.ChequeId}:{journal.Amount}:{journal.Version}:{journal.UpdatedDate}:{journal.UpdatedByUser}")
                .ToListAsync();
            return string.Join('|', payments.Concat(cheques).Concat(accounts).Concat(journals));
        }

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }

    private sealed class CountingFinancialEvaluator(IPaymentFinancialCollectionEvaluator inner)
        : IPaymentFinancialCollectionEvaluator
    {
        public int BatchCalls { get; private set; }
        public int LargestBatch { get; private set; }

        public FinancialCollectionEvaluation Evaluate(PaymentFinancialCollectionEvidence evidence) =>
            inner.Evaluate(evidence);

        public Task<IReadOnlyDictionary<int, FinancialCollectionEvaluation>> EvaluateManyAsync(
            IReadOnlyCollection<int> paymentIds,
            CancellationToken cancellationToken = default)
        {
            BatchCalls++;
            LargestBatch = Math.Max(LargestBatch, paymentIds.Count);
            return inner.EvaluateManyAsync(paymentIds, cancellationToken);
        }
    }
}
