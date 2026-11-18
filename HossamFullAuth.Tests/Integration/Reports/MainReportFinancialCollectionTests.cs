using System.IO.Compression;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.Report;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Report;
using Microsoft.EntityFrameworkCore;
using PaymentEntity = HossamFullAuth.Models.Entities.Payment;

namespace HossamFullAuth.Tests.Integration.Reports;

public sealed class MainReportFinancialCollectionTests
{
    [Fact]
    public async Task MainReport_UsesEvaluatorCategories_WithoutDoubleCounting()
    {
        await using var scenario = await FinancialReportScenario.CreateAsync();

        var report = await scenario.BuildMainAsync();

        Assert.Equal(600m, report.Totals.CollectedAmount);
        Assert.Equal(400m, report.Totals.PendingAmount);
        Assert.Equal(1_100m, report.Totals.AwaitingChequeClearanceAmount);
        Assert.Equal(700m, report.Totals.ReturnedAmount);
        Assert.Equal(1_700m, report.Totals.RequiresReviewAmount);
        Assert.Equal(2, report.Totals.RequiresReviewCount);
        Assert.Equal(50m, report.Totals.CollectedDateUnknownAmount);
        Assert.Equal(4_550m, report.Totals.TotalApplicableObligations);
        Assert.Equal(
            report.Totals.TotalApplicableObligations,
            report.Totals.CollectedAmount
            + report.Totals.PendingAmount
            + report.Totals.AwaitingChequeClearanceAmount
            + report.Totals.ReturnedAmount
            + report.Totals.RequiresReviewAmount
            + report.Totals.CollectedDateUnknownAmount);
        Assert.Contains("Financial data requiring review", report.PaymentClassificationMessage);
        Assert.Contains("no reliable collection date", report.PaymentClassificationMessage);
    }

    [Fact]
    public async Task SecurityDeposit_IsExcludedFromCollectedRevenueAndReportObligations()
    {
        await using var scenario = await FinancialReportScenario.CreateAsync();
        var heldDeposit = await scenario.Database.Context.ChequeWithOutDates.SingleAsync();
        heldDeposit.Amount = 25_000m;
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.ChangeTracker.Clear();

        var report = await scenario.BuildMainAsync();
        var unit = await scenario.BuildUnitAsync();

        Assert.Equal(600m, report.Totals.CollectedAmount);
        Assert.Equal(4_550m, report.Totals.TotalApplicableObligations);
        Assert.Equal(600m, unit.Summary.CollectedIncome);
        Assert.Equal(4_550m, unit.PaymentTotals.TotalScheduled);
        Assert.Equal(25_000m, await scenario.Database.Context.ChequeWithOutDates
            .Select(item => item.Amount).SingleAsync());
    }

    [Fact]
    public async Task DateRange_UsesCollectionDateForIncome_AndDueDateForUnresolvedObligations()
    {
        await using var scenario = await FinancialReportScenario.CreateAsync();

        var main = await scenario.BuildMainAsync();
        var unit = await scenario.BuildUnitAsync();

        Assert.Equal(600m, main.Totals.CollectedAmount);
        Assert.Contains(unit.Payments, payment =>
            payment.PaymentId == scenario.CashDueOutsideId
            && payment.CollectionDate == new DateTime(2026, 8, 5));
        Assert.Contains(unit.Payments, payment =>
            payment.PaymentId == scenario.WithdrawnDueOutsideId
            && payment.CollectionDate == new DateTime(2026, 8, 7));
        Assert.DoesNotContain(unit.Payments, payment => payment.PaymentId == scenario.ClearedOutsidePeriodId);
        Assert.DoesNotContain(unit.Payments, payment => payment.PaymentId == scenario.UnknownDateTransferId);
        Assert.Equal(400m, unit.Summary.PendingAmount);
        Assert.Equal(50m, unit.Summary.CollectedDateUnknownAmount);
        Assert.Contains("excluded from the selected date-range totals", unit.FinancialAttributionMessage);
    }

    [Fact]
    public async Task ContractAndProjectReports_UseTheSameEvaluatedFinancialFacts()
    {
        await using var scenario = await FinancialReportScenario.CreateAsync();

        var main = await scenario.BuildMainAsync();
        var unit = await scenario.BuildUnitAsync();
        var contract = Assert.Single(unit.Contracts);

        Assert.Equal(600m, contract.CollectedAmount);
        Assert.Equal(400m, contract.OutstandingAmount);
        Assert.Equal(1_100m, contract.AwaitingChequeClearanceAmount);
        Assert.Equal(700m, contract.ReturnedAmount);
        Assert.Equal(1_700m, contract.RequiresReviewAmount);
        Assert.Equal(50m, contract.CollectedDateUnknownAmount);
        Assert.Equal(main.Totals.CollectedAmount, unit.Summary.CollectedIncome);
        Assert.Equal(4_550m, unit.PaymentTotals.TotalScheduled);
        Assert.Equal(600m, unit.PaymentTotals.TotalCollected);
        Assert.Equal(1_700m, unit.PaymentTotals.TotalRequiresReview);
    }

    [Fact]
    public async Task ExcelAndLegacyAdapter_RenderTheSharedEvaluatedReportModel()
    {
        await using var scenario = await FinancialReportScenario.CreateAsync();

        var export = await scenario.Service.ExportExcelAsync(scenario.Filter);
        var adapter = new MainReportExcel(scenario.Service);
        var adapterBytes = await adapter.GenerateExcelAsync(new CreateMainReportViewModel
        {
            ProjectId = scenario.ProjectId,
            StartDate = FinancialReportScenario.FromDate,
            EndDate = FinancialReportScenario.ToDate
        });
        var worksheet = Worksheet(export.Content);
        var adapterWorksheet = Worksheet(adapterBytes);

        Assert.Equal(worksheet, adapterWorksheet);
        Assert.Contains("Outstanding Amount", worksheet, StringComparison.Ordinal);
        Assert.Contains("Awaiting Cheque Clearance", worksheet, StringComparison.Ordinal);
        Assert.Contains("Returned Amount", worksheet, StringComparison.Ordinal);
        Assert.Contains("Requires Review", worksheet, StringComparison.Ordinal);
        Assert.Contains("Collected - Date Unknown", worksheet, StringComparison.Ordinal);
        Assert.Contains("Total Applicable Obligations", worksheet, StringComparison.Ordinal);
        Assert.Contains("<v>600</v>", worksheet, StringComparison.Ordinal);
        Assert.Contains("<v>1700</v>", worksheet, StringComparison.Ordinal);
        Assert.Contains("<v>4550</v>", worksheet, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReportGeneration_IsReadOnly_AndUsesOneBatchEvaluation()
    {
        await using var scenario = await FinancialReportScenario.CreateAsync();
        var before = await scenario.SnapshotAsync();
        var counting = new CountingEvaluator(new PaymentFinancialCollectionEvaluator(
            scenario.Database.Context));
        var service = new MainReportService(scenario.Database.UnitOfWork, counting);

        await service.BuildPageAsync(scenario.Filter, includeReport: true);

        Assert.Equal(1, counting.BatchCalls);
        Assert.True(counting.LargestBatch >= 10);
        scenario.Database.Context.ChangeTracker.Clear();
        Assert.Equal(before, await scenario.SnapshotAsync());
    }

    private static string Worksheet(byte[] workbook)
    {
        using var archive = new ZipArchive(new MemoryStream(workbook), ZipArchiveMode.Read);
        using var reader = new StreamReader(
            archive.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        return reader.ReadToEnd();
    }

    private enum FinancialCase
    {
        Cash,
        Transfer,
        TransferUnknownDate,
        Outstanding,
        Received,
        SentToBank,
        Withdrawn,
        Returned,
        LegacyReceived,
        LegacySentToBank
    }

    private sealed class FinancialReportScenario : IAsyncDisposable
    {
        public static readonly DateTime FromDate = new(2026, 8, 1);
        public static readonly DateTime ToDate = new(2026, 8, 31);
        private int _sequence;

        private FinancialReportScenario(
            SqliteTestDatabase database,
            int projectId,
            int unitId,
            int contractId,
            int accountId,
            int batchId)
        {
            Database = database;
            ProjectId = projectId;
            UnitId = unitId;
            ContractId = contractId;
            AccountId = accountId;
            BatchId = batchId;
            Service = new MainReportService(
                database.UnitOfWork,
                new PaymentFinancialCollectionEvaluator(database.Context));
        }

        public SqliteTestDatabase Database { get; }
        public int ProjectId { get; }
        public int UnitId { get; }
        public int ContractId { get; }
        public int AccountId { get; }
        public int BatchId { get; }
        public MainReportService Service { get; }
        public int CashDueOutsideId { get; private set; }
        public int WithdrawnDueOutsideId { get; private set; }
        public int ClearedOutsidePeriodId { get; private set; }
        public int UnknownDateTransferId { get; private set; }
        public MainReportFilterViewModel Filter => new()
        {
            ProjectId = ProjectId,
            FromDate = FromDate,
            ToDate = ToDate
        };

        public static async Task<FinancialReportScenario> CreateAsync()
        {
            var database = await SqliteTestDatabase.CreateAsync();
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Report Owner");
            var project = TestDataBuilder.Project("Evaluated Report Project");
            var tenant = TestDataBuilder.Tenant("evaluated-report");
            var deposit = TestDataBuilder.Deposit();
            database.Context.AddRange(owner, project, tenant, deposit);
            await database.Context.SaveChangesAsync();
            project.OwnerId = owner.Id;
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Report Account",
                AccountValue = 25_000m,
            });
            database.Context.BankAccounts.Add(account);
            await database.Context.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id, "REPORT-1", UnitState.Occupied);
            database.Context.Units.Add(unit);
            await database.Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(
                unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            database.Context.Contracts.Add(contract);
            var batch = TestDataBuilder.Audit(new ChequeBankBatch
            {
                BatchNumber = "REPORT-BATCH",
                SubmissionDate = new DateTime(2026, 8, 3),
                BankAccountsId = account.Id,
                Notes = string.Empty,
                BankReceiptReference = string.Empty,
                BankReceiptAttachment = string.Empty
            });
            database.Context.ChequeBankBatches.Add(batch);
            await database.Context.SaveChangesAsync();
            var scenario = new FinancialReportScenario(
                database, project.Id, unit.Id, contract.Id, account.Id, batch.Id);

            scenario.CashDueOutsideId = (await scenario.AddPaymentAsync(
                FinancialCase.Cash, 100m, new DateTime(2026, 7, 10), new DateTime(2026, 8, 5))).Id;
            await scenario.AddPaymentAsync(
                FinancialCase.Transfer, 200m, new DateTime(2026, 8, 10), new DateTime(2026, 8, 6));
            scenario.WithdrawnDueOutsideId = (await scenario.AddPaymentAsync(
                FinancialCase.Withdrawn, 300m, new DateTime(2026, 7, 20), new DateTime(2026, 8, 7))).Id;
            await scenario.AddPaymentAsync(FinancialCase.Outstanding, 400m, new DateTime(2026, 8, 11));
            await scenario.AddPaymentAsync(FinancialCase.Received, 500m, new DateTime(2026, 8, 12));
            await scenario.AddPaymentAsync(FinancialCase.SentToBank, 600m, new DateTime(2026, 8, 13));
            await scenario.AddPaymentAsync(FinancialCase.Returned, 700m, new DateTime(2026, 8, 14));
            await scenario.AddPaymentAsync(FinancialCase.LegacyReceived, 800m, new DateTime(2026, 8, 15));
            await scenario.AddPaymentAsync(FinancialCase.LegacySentToBank, 900m, new DateTime(2026, 8, 16));
            scenario.UnknownDateTransferId = (await scenario.AddPaymentAsync(
                FinancialCase.TransferUnknownDate, 50m, new DateTime(2026, 8, 17))).Id;
            scenario.ClearedOutsidePeriodId = (await scenario.AddPaymentAsync(
                FinancialCase.Withdrawn, 1_000m, new DateTime(2026, 8, 18), new DateTime(2026, 9, 2))).Id;
            database.Context.ChangeTracker.Clear();
            return scenario;
        }

        private async Task<PaymentEntity> AddPaymentAsync(
            FinancialCase financialCase,
            decimal amount,
            DateTime dueDate,
            DateTime? collectionDate = null)
        {
            var payment = TestDataBuilder.Audit(new PaymentEntity
            {
                ContractId = ContractId,
                Amount = amount,
                Date = dueDate,
                ObligationPeriodStart = dueDate.Date,
                ObligationPeriodEnd = dueDate.Date,
                Type = PaymentType.RentPayment,
                TypeOfPayment = financialCase == FinancialCase.Cash
                    ? TypeOfPayment.Cash
                    : financialCase is FinancialCase.Transfer or FinancialCase.TransferUnknownDate
                        ? TypeOfPayment.BankTransfer
                        : TypeOfPayment.Cheque,
                State = financialCase switch
                {
                    FinancialCase.Cash or FinancialCase.Transfer or FinancialCase.TransferUnknownDate
                        or FinancialCase.Withdrawn or FinancialCase.LegacyReceived
                        or FinancialCase.LegacySentToBank => State.ClearPayment,
                    FinancialCase.Returned => State.BouncePayment,
                    _ => State.PendingPayment
                },
                WorkflowGeneration = financialCase is FinancialCase.LegacyReceived
                    or FinancialCase.LegacySentToBank
                    ? null
                    : PaymentWorkflowGeneration.V2,
                Notes = string.Empty
            });

            if (financialCase == FinancialCase.Cash)
            {
                payment.Cash = TestDataBuilder.Audit(new Cash
                {
                    Amount = amount,
                    ReceivedDate = collectionDate!.Value,
                    BankStateAtt = string.Empty,
                    DepositRecAtt = string.Empty
                });
            }
            else if (financialCase is FinancialCase.Transfer or FinancialCase.TransferUnknownDate)
            {
                payment.Transfer = TestDataBuilder.Audit(new Transfer
                {
                    Amount = amount,
                    DateOfCollect = collectionDate,
                    TransferApprovalAtt = string.Empty,
                    BankStateAtt = string.Empty
                });
            }
            else if (financialCase != FinancialCase.Outstanding)
            {
                payment.Chqeue = Cheque(financialCase, amount, collectionDate);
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
                        SettlementDate = collectionDate!.Value
                    }));
                await Database.Context.SaveChangesAsync();
            }
            return payment;
        }

        private Cheque Cheque(FinancialCase financialCase, decimal amount, DateTime? collectionDate)
        {
            var sent = financialCase is FinancialCase.SentToBank or FinancialCase.Withdrawn
                or FinancialCase.Returned or FinancialCase.LegacySentToBank;
            return TestDataBuilder.Audit(new Cheque
            {
                Amount = amount,
                ReceivedDate = new DateTime(2026, 8, 1),
                DateInsideAccount = sent ? new DateTime(2026, 8, 3) : null,
                DateOfCollect = financialCase == FinancialCase.Withdrawn ? collectionDate : null,
                ReturnedDate = financialCase == FinancialCase.Returned ? new DateTime(2026, 8, 20) : null,
                ReturnReason = financialCase == FinancialCase.Returned ? "Returned by bank" : string.Empty,
                BankName = "Report Bank",
                ChequeNo = $"REPORT-{++_sequence}",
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

        public Task<MainReportViewModel> BuildMainAsync() =>
            Service.BuildPageAsync(Filter, includeReport: true);

        public Task<UnitFinancialHistoryViewModel> BuildUnitAsync() =>
            Service.BuildUnitFinancialHistoryAsync(new UnitFinancialHistoryFilterViewModel
            {
                UnitId = UnitId,
                FromDate = FromDate,
                ToDate = ToDate
            });

        public async Task<string> SnapshotAsync()
        {
            var payments = await Database.Context.Payments.AsNoTracking().OrderBy(item => item.Id)
                .Select(item => $"P:{item.Id}:{item.State}:{item.WorkflowGeneration}:{item.Version}:{item.UpdatedDate}")
                .ToListAsync();
            var cheques = await Database.Context.Cheques.AsNoTracking().OrderBy(item => item.Id)
                .Select(item => $"C:{item.Id}:{item.Status}:{item.Version}:{item.UpdatedDate}")
                .ToListAsync();
            var accounts = await Database.Context.BankAccounts.AsNoTracking().OrderBy(item => item.Id)
                .Select(item => $"A:{item.Id}:{item.AccountValue}:{item.Version}:{item.UpdatedDate}")
                .ToListAsync();
            var journals = await Database.Context.ChequeSettlementJournals.AsNoTracking().OrderBy(item => item.Id)
                .Select(item => $"J:{item.Id}:{item.PaymentId}:{item.ChequeId}:{item.Amount}:{item.Version}:{item.UpdatedDate}")
                .ToListAsync();
            return string.Join('|', payments.Concat(cheques).Concat(accounts).Concat(journals));
        }

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }

    private sealed class CountingEvaluator(IPaymentFinancialCollectionEvaluator inner)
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
