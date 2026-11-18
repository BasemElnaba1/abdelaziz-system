using System.ComponentModel.DataAnnotations;
using System.IO.Compression;
using System.Text;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Report;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Report;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Tests.Integration.Reports;

public sealed class MainReportTests
{
    public static TheoryData<(DateTime Start, DateTime End)[], int> VacancyScenarios => new()
    {
        { [], 365 },
        { [(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31))], 0 },
        { [(new DateTime(2026, 3, 1), new DateTime(2026, 12, 31))], 59 },
        { [(new DateTime(2026, 1, 1), new DateTime(2026, 9, 30))], 92 },
        {
            [
                (new DateTime(2026, 1, 1), new DateTime(2026, 3, 31)),
                (new DateTime(2026, 7, 1), new DateTime(2026, 12, 31))
            ], 91
        },
        {
            [
                (new DateTime(2026, 1, 1), new DateTime(2026, 6, 30)),
                (new DateTime(2026, 6, 15), new DateTime(2026, 12, 31))
            ], 0
        },
        {
            [
                (new DateTime(2026, 1, 1), new DateTime(2026, 6, 30)),
                (new DateTime(2026, 7, 1), new DateTime(2026, 12, 31))
            ], 0
        },
        { [(new DateTime(2025, 10, 1), new DateTime(2026, 3, 31))], 275 },
        { [(new DateTime(2026, 10, 1), new DateTime(2027, 3, 31))], 273 },
        { [(new DateTime(2025, 1, 1), new DateTime(2027, 12, 31))], 0 }
    };

    [Theory]
    [MemberData(nameof(VacancyScenarios))]
    public async Task MainReport_CalculatesVacancyWithoutDoubleCountingIntervals(
        (DateTime Start, DateTime End)[] intervals,
        int expectedVacantDays)
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        foreach (var interval in intervals)
        {
            await scenario.AddContractAsync(scenario.Units[0], interval.Start, interval.End);
        }

        var report = await scenario.BuildAsync();

        Assert.Equal(expectedVacantDays, Assert.Single(report.Rows).VacantDays);
    }

    [Fact]
    public async Task MainReport_MultipleUnitsContractsAndGap_PreservesFinancialAndVacancyTotals()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 3);
        await scenario.AddContractAsync(
            scenario.Units[0], new DateTime(2025, 12, 1), new DateTime(2027, 1, 31), 12_000);
        await scenario.AddContractAsync(
            scenario.Units[2], new DateTime(2026, 1, 1), new DateTime(2026, 3, 31), 3_000);
        await scenario.AddContractAsync(
            scenario.Units[2], new DateTime(2026, 7, 1), new DateTime(2026, 12, 31), 6_000);

        var report = await scenario.BuildAsync();
        var rows = report.Rows.ToDictionary(row => row.UnitNumber);

        Assert.Equal(3, report.Rows.Count);
        Assert.Equal(0, rows["U-1"].VacantDays);
        Assert.Equal(365, rows["U-2"].VacantDays);
        Assert.Equal(91, rows["U-3"].VacantDays);
        Assert.Equal(21_000, report.Totals.ContractValue);
        Assert.Equal(456, report.Totals.VacantDays);
    }

    [Fact]
    public async Task MainReport_OnlyClearedExpenseForSelectedUnit_IsIncluded()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 2);
        await scenario.AddExpenseAsync(scenario.Units[0], 50, isDone: true);
        await scenario.AddExpenseAsync(scenario.Units[0], 25, isDone: false);
        await scenario.AddExpenseAsync(scenario.Units[1], 75, isDone: true);
        await scenario.AddExpenseAsync(null, 999, isDone: true);

        var report = await scenario.BuildAsync();
        var rows = report.Rows.ToDictionary(row => row.UnitNumber);

        Assert.Equal(50, rows["U-1"].UnitExpenses);
        Assert.Equal(75, rows["U-2"].UnitExpenses);
        Assert.Equal(125, report.Totals.UnitExpenses);
    }

    [Fact]
    public async Task MainReport_ExpenseDateRange_IsInclusiveForEntireToDate()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        await scenario.AddExpenseAsync(
            scenario.Units[0], 10, true, new DateTime(2026, 1, 1, 8, 0, 0));
        await scenario.AddExpenseAsync(
            scenario.Units[0], 20, true, new DateTime(2026, 12, 31, 23, 59, 59));
        await scenario.AddExpenseAsync(
            scenario.Units[0], 40, true, new DateTime(2027, 1, 1, 0, 0, 0));

        var row = Assert.Single((await scenario.BuildAsync()).Rows);

        Assert.Equal(30m, row.UnitExpenses);
    }

    [Fact]
    public async Task MainReport_PaidExpenseSurvivesParentSoftDelete_WhilePendingPlaceholderDoesNot()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        var paid = await scenario.AddExpenseAsync(scenario.Units[0], 125, true);
        var pending = await scenario.AddExpenseAsync(scenario.Units[0], 50, false);

        scenario.Database.UnitOfWork.ExpensesRepository.SoftDeleteForRequest(paid.RequestId);
        scenario.Database.UnitOfWork.RequestRepository.SoftDeleteRequest(paid.RequestId!.Value);
        scenario.Database.UnitOfWork.ExpensesRepository.SoftDeleteForRequest(pending.RequestId);
        scenario.Database.UnitOfWork.RequestRepository.SoftDeleteRequest(pending.RequestId!.Value);
        scenario.Database.UnitOfWork.CommitChanges();
        scenario.Database.Context.ChangeTracker.Clear();

        var row = Assert.Single((await scenario.BuildAsync()).Rows);
        Assert.Equal(125m, row.UnitExpenses);
        Assert.False((await scenario.Database.Context.Expenses.FindAsync(paid.Id))!.IsDeleted);
        Assert.True((await scenario.Database.Context.Expenses.FindAsync(pending.Id))!.IsDeleted);
    }

    [Fact]
    public async Task MainReport_ClosedContract_UsesLifecycleDateForVacancy()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        var contract = await scenario.AddContractAsync(
            scenario.Units[0], new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
        scenario.Database.Context.CloseContracts.Add(TestDataBuilder.Audit(new CloseContract
        {
            ContractId = contract.Id,
            Date = new DateTime(2026, 5, 31),
            ContractClosingFormAtt = string.Empty,
            ExpensesBillAtt = string.Empty,
            WaterAndElectriyBillAtt = string.Empty
        }));
        await scenario.Database.Context.SaveChangesAsync();

        var row = Assert.Single((await scenario.BuildAsync()).Rows);

        Assert.Equal(new DateTime(2026, 5, 31), row.ContractEndDate);
        Assert.Equal(214, row.VacantDays);
    }

    [Fact]
    public async Task MainReport_MultiUnitLink_AddsOccupancyWithoutDuplicatingContractValue()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 2);
        var contract = await scenario.AddContractAsync(
            scenario.Units[0], new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 12_000);
        scenario.Database.Context.MultiUnits.Add(TestDataBuilder.Audit(new MultiUnit
        {
            ContractId = contract.Id,
            UnitId = scenario.Units[1].Id
        }));
        await scenario.Database.Context.SaveChangesAsync();

        var report = await scenario.BuildAsync();
        var rows = report.Rows.ToDictionary(row => row.UnitNumber);

        Assert.Equal(0, rows["U-1"].VacantDays);
        Assert.Equal(0, rows["U-2"].VacantDays);
        Assert.Equal(12_000, rows["U-1"].ContractValue);
        Assert.Equal(0, rows["U-2"].ContractValue);
        Assert.Equal(12_000, report.Totals.ContractValue);
    }

    [Fact]
    public async Task MainReport_WhenDuePeriodIsNotPersisted_DisablesClassificationInsteadOfGuessing()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        var contract = await scenario.AddContractAsync(
            scenario.Units[0], new DateTime(2025, 12, 1), new DateTime(2027, 1, 31));
        var first = TestDataBuilder.Payment(contract.Id, 100, new DateTime(2026, 1, 1));
        var second = TestDataBuilder.Payment(contract.Id, 200, new DateTime(2026, 6, 1));
        first.ObligationPeriodStart = first.ObligationPeriodEnd = null;
        second.ObligationPeriodStart = second.ObligationPeriodEnd = null;
        scenario.Database.Context.Payments.AddRange(
            first,
            second,
            TestDataBuilder.Payment(contract.Id, 300, new DateTime(2026, 12, 1), State.PendingPayment));
        await scenario.Database.Context.SaveChangesAsync();

        var report = await scenario.BuildAsync();

        Assert.False(report.PaymentClassificationAvailable);
        Assert.All(report.Rows, row =>
        {
            Assert.Equal(0, row.PreviousYearCollected);
            Assert.Equal(0, row.CurrentYearCollected);
            Assert.Equal(0, row.DeferredToNextYear);
            Assert.Equal(300, row.UnclassifiedCollected);
        });
        Assert.Contains("not guessed", report.PaymentClassificationMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MainReport_ObligationPeriods_ClassifyWithoutDoubleCounting()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        var contract = await scenario.AddContractAsync(
            scenario.Units[0], new DateTime(2025, 1, 1), new DateTime(2027, 12, 31));
        var previous = TestDataBuilder.Payment(contract.Id, 100, new DateTime(2026, 2, 1));
        previous.ObligationPeriodStart = new DateTime(2025, 1, 1);
        previous.ObligationPeriodEnd = new DateTime(2025, 12, 31);
        var current = TestDataBuilder.Payment(contract.Id, 200, new DateTime(2026, 3, 1));
        current.ObligationPeriodStart = new DateTime(2026, 1, 1);
        current.ObligationPeriodEnd = new DateTime(2026, 12, 31);
        var deferred = TestDataBuilder.Payment(contract.Id, 300, new DateTime(2026, 4, 1));
        deferred.ObligationPeriodStart = new DateTime(2027, 1, 1);
        deferred.ObligationPeriodEnd = new DateTime(2027, 12, 31);
        scenario.Database.Context.Payments.AddRange(previous, current, deferred);
        await scenario.Database.Context.SaveChangesAsync();

        var report = await scenario.BuildAsync();

        Assert.True(report.PaymentClassificationAvailable);
        Assert.Equal(100, report.Totals.PreviousYearCollected);
        Assert.Equal(200, report.Totals.CurrentYearCollected);
        Assert.Equal(300, report.Totals.DeferredToNextYear);
        Assert.Equal(600,
            report.Totals.PreviousYearCollected
            + report.Totals.CurrentYearCollected
            + report.Totals.DeferredToNextYear
            + report.Totals.UnclassifiedCollected);
    }

    [Fact]
    public void MainReport_InvalidDateRange_IsRejectedByValidation()
    {
        var model = new MainReportFilterViewModel
        {
            ProjectId = 1,
            FromDate = new DateTime(2026, 12, 31),
            ToDate = new DateTime(2026, 1, 1)
        };
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(model, new ValidationContext(model), results, true);

        Assert.False(valid);
    }

    [Fact]
    public async Task MainReport_ExportsValidExcelAndPdfDocuments()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        var filter = scenario.Filter;

        var excel = await scenario.Service.ExportExcelAsync(filter);
        var pdf = await scenario.Service.ExportPdfAsync(filter);

        using var archive = new ZipArchive(new MemoryStream(excel.Content), ZipArchiveMode.Read);
        var worksheetEntry = archive.GetEntry("xl/worksheets/sheet1.xml");
        Assert.NotNull(worksheetEntry);
        Assert.NotNull(archive.GetEntry("xl/styles.xml"));
        using var reader = new StreamReader(worksheetEntry!.Open());
        var worksheet = await reader.ReadToEndAsync();
        Assert.Contains("Collected Amount", worksheet, StringComparison.Ordinal);
        Assert.Contains("Net Income", worksheet, StringComparison.Ordinal);
        Assert.Contains("Current Status", worksheet, StringComparison.Ordinal);
        Assert.StartsWith("%PDF-1.4", Encoding.Latin1.GetString(pdf.Content, 0, 8), StringComparison.Ordinal);
        Assert.Contains(
            "Payment Period Classification",
            Encoding.Latin1.GetString(pdf.Content),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task MainReport_ShowsCollectedPendingExpensesNetAndStatus()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        scenario.Units[0].State = UnitState.Occupied;
        var contract = await scenario.AddContractAsync(
            scenario.Units[0], new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
        await scenario.AddPaymentAsync(contract, 1_000, new DateTime(2026, 2, 1), State.ClearPayment);
        await scenario.AddPaymentAsync(contract, 400, new DateTime(2026, 3, 1), State.PendingPayment);
        await scenario.AddExpenseAsync(scenario.Units[0], 250, isDone: true);

        var row = Assert.Single((await scenario.BuildAsync()).Rows);

        Assert.Equal(1_000, row.CollectedAmount);
        Assert.Equal(400, row.PendingAmount);
        Assert.Equal(250, row.UnitExpenses);
        Assert.Equal(750, row.NetIncome);
        Assert.Equal("Occupied", row.CurrentStatus);
    }

    [Fact]
    public async Task UnitHistory_UnitWithNoContracts_IsFullyVacantForSelectedPeriod()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);

        var report = await scenario.BuildUnitAsync(
            scenario.Units[0],
            new DateTime(2026, 1, 1),
            new DateTime(2026, 1, 31));

        Assert.Empty(report.Contracts);
        Assert.Empty(report.Payments);
        Assert.Equal(31, report.Summary.VacantDays);
        Assert.Equal(0, report.Summary.OccupiedDays);
        Assert.Equal(0, report.Summary.NetIncome);
    }

    [Fact]
    public async Task UnitHistory_MultipleContractsPaymentsExpensesAndGap_CalculatesFinancialSummary()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        var first = await scenario.AddContractAsync(
            scenario.Units[0], new DateTime(2026, 1, 1), new DateTime(2026, 3, 31), 3_000);
        var second = await scenario.AddContractAsync(
            scenario.Units[0], new DateTime(2026, 7, 1), new DateTime(2026, 12, 31), 6_000);
        await scenario.AddPaymentAsync(first, 1_000, new DateTime(2026, 2, 1), State.ClearPayment);
        await scenario.AddPaymentAsync(first, 500, new DateTime(2026, 3, 1), State.PendingPayment);
        await scenario.AddPaymentAsync(second, 2_000, new DateTime(2026, 8, 1), State.ClearPayment);
        await scenario.AddExpenseAsync(scenario.Units[0], 400, isDone: true);
        await scenario.AddExpenseAsync(scenario.Units[0], 900, isDone: false);

        var report = await scenario.BuildUnitAsync(
            scenario.Units[0],
            new DateTime(2026, 1, 1),
            new DateTime(2026, 12, 31));

        Assert.Equal(2, report.Summary.ContractCount);
        Assert.Equal(9_000, report.Summary.ContractValue);
        Assert.Equal(3_000, report.Summary.CollectedIncome);
        Assert.Equal(500, report.Summary.PendingAmount);
        Assert.Equal(400, report.Summary.Expenses);
        Assert.Equal(2_600, report.Summary.NetIncome);
        Assert.Equal(91, report.Summary.VacantDays);
        Assert.Equal(274, report.Summary.OccupiedDays);
        Assert.Equal(3_500, report.PaymentTotals.TotalScheduled);
        Assert.Equal(2, report.Contracts.Count);
        Assert.Equal(3, report.Payments.Count);
        Assert.Equal(2, report.Expenses.Count);
    }

    [Fact]
    public async Task UnitHistory_DateRange_ClipsContractOccupancyAtBoundaries()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        var contract = await scenario.AddContractAsync(
            scenario.Units[0], new DateTime(2025, 12, 1), new DateTime(2026, 2, 28), 9_000);
        await scenario.AddPaymentAsync(contract, 750, new DateTime(2026, 1, 15), State.ClearPayment);

        var report = await scenario.BuildUnitAsync(
            scenario.Units[0],
            new DateTime(2026, 1, 1),
            new DateTime(2026, 1, 31));

        Assert.Single(report.Contracts);
        Assert.Equal(31, report.Summary.OccupiedDays);
        Assert.Equal(0, report.Summary.VacantDays);
        Assert.Equal(750, report.Summary.CollectedIncome);
    }

    [Fact]
    public async Task UnitHistory_LinkedMultiUnitContract_DoesNotDuplicateFinancialTotals()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 2);
        var contract = await scenario.AddContractAsync(
            scenario.Units[0], new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 12_000);
        await scenario.AddPaymentAsync(contract, 1_000, new DateTime(2026, 2, 1), State.ClearPayment);
        scenario.Database.Context.MultiUnits.Add(TestDataBuilder.Audit(new MultiUnit
        {
            ContractId = contract.Id,
            UnitId = scenario.Units[1].Id
        }));
        await scenario.Database.Context.SaveChangesAsync();

        var report = await scenario.BuildUnitAsync(
            scenario.Units[1],
            new DateTime(2026, 1, 1),
            new DateTime(2026, 12, 31));

        Assert.True(report.HasLinkedContractFinancials);
        Assert.Single(report.Contracts);
        Assert.False(report.Contracts[0].IsPrimaryUnit);
        Assert.Single(report.Payments);
        Assert.False(report.Payments[0].IsPrimaryUnit);
        Assert.Equal(0, report.Summary.ContractValue);
        Assert.Equal(0, report.Summary.CollectedIncome);
        Assert.Contains("no per-unit allocation", report.FinancialAttributionMessage);
    }

    [Fact]
    public async Task UnitHistory_ExpenseRows_PreserveRequestSupplierTrace()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        await scenario.AddExpenseAsync(scenario.Units[0], 325, isDone: true);

        var report = await scenario.BuildUnitAsync(
            scenario.Units[0],
            new DateTime(2026, 1, 1),
            new DateTime(2026, 12, 31));
        var expense = Assert.Single(report.Expenses);

        Assert.Equal("Maintenance", expense.ExpenseType);
        Assert.Equal("Supplier", expense.Supplier);
        Assert.Equal(scenario.Supplier.Id, expense.SupplierId);
        Assert.NotNull(expense.RequestId);
        Assert.StartsWith("Req-", expense.RequestReference, StringComparison.Ordinal);
        Assert.Equal("Request", expense.SourceType);
        Assert.Equal(325, report.TotalUnitExpenses);
    }

    [Fact]
    public async Task UnitHistory_PendingExpenseRemainsVisibleButDoesNotReduceNetIncome()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        var contract = await scenario.AddContractAsync(
            scenario.Units[0], new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
        await scenario.AddPaymentAsync(contract, 1_000, new DateTime(2026, 2, 1), State.ClearPayment);
        await scenario.AddExpenseAsync(scenario.Units[0], 250, isDone: true);
        await scenario.AddExpenseAsync(scenario.Units[0], 700, isDone: false);

        var report = await scenario.BuildUnitAsync(
            scenario.Units[0],
            new DateTime(2026, 1, 1),
            new DateTime(2026, 12, 31));

        Assert.Equal(2, report.Expenses.Count);
        Assert.Contains(report.Expenses, expense => expense.Status == "Pending" && expense.Amount == 700m);
        Assert.Equal(250m, report.Summary.Expenses);
        Assert.Equal(700m, report.Summary.PendingExpenses);
        Assert.Equal(750m, report.Summary.NetIncome);
        Assert.Equal(250m, report.TotalUnitExpenses);
    }

    [Fact]
    public async Task ExpenseReporting_UsesLedgerEvidenceAndSeparatesReversedReviewAndPending()
    {
        await using var scenario = await ReportScenario.CreateAsync(unitCount: 1);
        var contract = await scenario.AddContractAsync(
            scenario.Units[0], new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
        await scenario.AddPaymentAsync(contract, 1_000m, new DateTime(2026, 2, 1), State.ClearPayment);
        await scenario.AddExpenseAsync(scenario.Units[0], 200m, isDone: true);
        await scenario.AddExpenseAsync(
            scenario.Units[0], 300m, isDone: false, reversed: true);
        await scenario.AddExpenseAsync(
            scenario.Units[0], 400m, isDone: true, ledgerBacked: false);
        await scenario.AddExpenseAsync(scenario.Units[0], 500m, isDone: false);

        var main = await scenario.BuildAsync();
        var unit = await scenario.BuildUnitAsync(
            scenario.Units[0],
            new DateTime(2026, 1, 1),
            new DateTime(2026, 12, 31));

        Assert.Equal(200m, Assert.Single(main.Rows).UnitExpenses);
        Assert.Equal(200m, unit.Summary.Expenses);
        Assert.Equal(500m, unit.Summary.PendingExpenses);
        Assert.Equal(800m, unit.Summary.NetIncome);
        Assert.Contains(unit.Expenses, expense => expense.Amount == 200m && expense.Status == "Paid");
        Assert.Contains(unit.Expenses, expense => expense.Amount == 300m && expense.Status == "Payment Reversed");
        Assert.Contains(unit.Expenses, expense => expense.Amount == 400m && expense.Status == "Requires Review");
        Assert.Contains(unit.Expenses, expense => expense.Amount == 500m && expense.Status == "Pending");
    }

    private sealed class ReportScenario : IAsyncDisposable
    {
        private ReportScenario(
            SqliteTestDatabase database,
            Project project,
            Tenant tenant,
            Deposit deposit,
            Supplier supplier,
            TypeOfService serviceType,
            BankAccounts expenseAccount,
            List<Unit> units)
        {
            Database = database;
            Project = project;
            Tenant = tenant;
            Deposit = deposit;
            Supplier = supplier;
            ServiceType = serviceType;
            ExpenseAccount = expenseAccount;
            Units = units;
            Service = new MainReportService(
                database.UnitOfWork,
                new PaymentFinancialCollectionEvaluator(database.Context));
        }

        public SqliteTestDatabase Database { get; }
        public Project Project { get; }
        public Tenant Tenant { get; }
        public Deposit Deposit { get; }
        public Supplier Supplier { get; }
        public TypeOfService ServiceType { get; }
        public BankAccounts ExpenseAccount { get; }
        public List<Unit> Units { get; }
        public MainReportService Service { get; }
        public MainReportFilterViewModel Filter => new()
        {
            ProjectId = Project.Id,
            FromDate = new DateTime(2026, 1, 1),
            ToDate = new DateTime(2026, 12, 31)
        };

        public static async Task<ReportScenario> CreateAsync(int unitCount)
        {
            var database = await SqliteTestDatabase.CreateAsync();
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var project = TestDataBuilder.Project("Report Project");
            var tenant = TestDataBuilder.Tenant();
            var deposit = TestDataBuilder.Deposit();
            var supplier = TestDataBuilder.Supplier();
            var serviceType = TestDataBuilder.ServiceType();
            var owner = TestDataBuilder.Owner(null!, "Report Expense Owner");
            owner.ApplicationUserId = null;
            database.Context.AddRange(project, tenant, deposit, supplier, serviceType, owner);
            await database.Context.SaveChangesAsync();
            var expenseAccount = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Report Expense Account",
                AccountValue = 100_000m
            });
            database.Context.BankAccounts.Add(expenseAccount);
            await database.Context.SaveChangesAsync();

            var units = Enumerable.Range(1, unitCount)
                .Select(index => TestDataBuilder.Unit(project.Id, $"U-{index}"))
                .ToList();
            database.Context.Units.AddRange(units);
            await database.Context.SaveChangesAsync();
            return new ReportScenario(
                database,
                project,
                tenant,
                deposit,
                supplier,
                serviceType,
                expenseAccount,
                units);
        }

        public async Task<Contract> AddContractAsync(
            Unit unit,
            DateTime start,
            DateTime end,
            decimal amount = 12_000)
        {
            var contract = TestDataBuilder.Contract(unit.Id, Tenant.Id, Deposit.Id, start, end, amount);
            Database.Context.Contracts.Add(contract);
            await Database.Context.SaveChangesAsync();
            return contract;
        }

        public async Task<Models.Entities.Expenses> AddExpenseAsync(
            Unit? unit,
            decimal amount,
            bool isDone,
            DateTime? date = null,
            bool ledgerBacked = true,
            bool reversed = false)
        {
            var request = TestDataBuilder.Request(
                Project.Id, unit?.Id, Supplier.Id, ServiceType.Id);
            Database.Context.Requests.Add(request);
            await Database.Context.SaveChangesAsync();
            var expense = TestDataBuilder.Expense(request.Id, amount, isDone);
            if (date.HasValue) expense.Date = date.Value;
            Database.Context.Expenses.Add(expense);
            await Database.Context.SaveChangesAsync();
            if ((isDone && ledgerBacked) || reversed)
            {
                var balanceBefore = ExpenseAccount.AccountValue;
                ExpenseAccount.AccountValue -= amount;
                expense.BankAccountsId = ExpenseAccount.Id;
                expense.RequiresBankAccountTransaction = true;
                Database.Context.BankAccountTransactions.Add(TestDataBuilder.Audit(
                    new BankAccountTransaction
                    {
                        BankAccountId = ExpenseAccount.Id,
                        ExpenseId = expense.Id,
                        TransactionType = BankAccountTransactionType.ExpensePayment,
                        Direction = BankAccountTransactionDirection.Debit,
                        Amount = amount,
                        BalanceBefore = balanceBefore,
                        BalanceAfter = ExpenseAccount.AccountValue,
                        TransactionDate = expense.Date,
                        Description = $"Expense #{expense.Id} payment"
                    }));
                await Database.Context.SaveChangesAsync();
            }
            if (reversed)
            {
                var balanceBefore = ExpenseAccount.AccountValue;
                ExpenseAccount.AccountValue += amount;
                expense.IsDone = false;
                expense.BankAccountsId = null;
                Database.Context.BankAccountTransactions.Add(TestDataBuilder.Audit(
                    new BankAccountTransaction
                    {
                        BankAccountId = ExpenseAccount.Id,
                        ExpenseId = expense.Id,
                        TransactionType = BankAccountTransactionType.ExpenseReversal,
                        Direction = BankAccountTransactionDirection.Credit,
                        Amount = amount,
                        BalanceBefore = balanceBefore,
                        BalanceAfter = ExpenseAccount.AccountValue,
                        TransactionDate = expense.Date,
                        Description = $"Expense #{expense.Id} reversal"
                    }));
            }
            await Database.Context.SaveChangesAsync();
            return expense;
        }

        public async Task<Payment> AddPaymentAsync(
            Contract contract,
            decimal amount,
            DateTime date,
            State state)
        {
            var payment = TestDataBuilder.Payment(contract.Id, amount, date, state);
            if (state == State.PendingPayment)
            {
                payment.WorkflowGeneration = PaymentWorkflowGeneration.V2;
                payment.Cash = null!;
                payment.CashId = null;
            }
            Database.Context.Payments.Add(payment);
            await Database.Context.SaveChangesAsync();
            return payment;
        }

        public Task<MainReportViewModel> BuildAsync() => Service.BuildPageAsync(Filter, includeReport: true);

        public Task<UnitFinancialHistoryViewModel> BuildUnitAsync(
            Unit unit,
            DateTime? fromDate = null,
            DateTime? toDate = null) => Service.BuildUnitFinancialHistoryAsync(
            new UnitFinancialHistoryFilterViewModel
            {
                UnitId = unit.Id,
                FromDate = fromDate,
                ToDate = toDate
            });

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}
