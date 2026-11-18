using HossamFullAuth.Services.Expenses;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.Expenses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Expenses;

public sealed class ExpenseScheduleTests
{
    [Fact]
    public async Task CreateForRequest_RunTwice_CreatesExpectedRowsWithoutDuplicates()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var request = await SeedRequestAsync(database, paymentCount: 3);
        var service = CreateService(database);

        Assert.True(service.CreateForRequest(request.Id));
        Assert.True(service.CreateForRequest(request.Id));

        Assert.Equal(3, await database.Context.Expenses.CountAsync(row => row.RequestId == request.Id));
    }

    [Fact]
    public async Task CreateForSupplierContract_RunTwice_IsIdempotent()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var contract = await SeedSupplierContractAsync(database, paymentCount: 3);
        var service = CreateService(database);

        Assert.True(service.CreateForSupplierContract(contract.Id));
        Assert.True(service.CreateForSupplierContract(contract.Id));

        Assert.Equal(3, await database.Context.Expenses.CountAsync(row => row.SupplierContractId == contract.Id));
    }

    [Fact]
    public async Task ChangePaymentCount_IncreaseThenSafeDecrease_ChangesOnlyPlaceholders()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var request = await SeedRequestAsync(database, paymentCount: 2);
        var service = CreateService(database);
        Assert.True(service.CreateForRequest(request.Id));

        var increase = service.ChangePaymentCount(request.Id, ExpenseSourceType.Request, 4);
        var decrease = service.ChangePaymentCount(request.Id, ExpenseSourceType.Request, 1);

        Assert.True(increase.Succeeded);
        Assert.True(decrease.Succeeded);
        Assert.Single(await database.Context.Expenses.Where(row => row.RequestId == request.Id).ToListAsync());
    }

    [Fact]
    public async Task ChangePaymentCount_Decrease_PreservesPaidRow()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var request = await SeedRequestAsync(database, paymentCount: 3);
        var service = CreateService(database);
        Assert.True(service.CreateForRequest(request.Id));
        var paid = await database.Context.Expenses.FirstAsync(row => row.RequestId == request.Id);
        paid.Amount = 125;
        paid.IsDone = true;
        await database.Context.SaveChangesAsync();

        var result = service.ChangePaymentCount(request.Id, ExpenseSourceType.Request, 1);

        Assert.True(result.Succeeded);
        var remaining = Assert.Single(await database.Context.Expenses
            .Where(row => row.RequestId == request.Id).ToListAsync());
        Assert.Equal(paid.Id, remaining.Id);
        Assert.True(remaining.IsDone);
    }

    [Fact]
    public async Task ChangePaymentCount_WhenMeaningfulPendingWouldBeLost_RejectsWithoutChanges()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var request = await SeedRequestAsync(database, paymentCount: 2);
        var service = CreateService(database);
        Assert.True(service.CreateForRequest(request.Id));
        var meaningful = await database.Context.Expenses.FirstAsync(row => row.RequestId == request.Id);
        meaningful.Description = "Employee-entered invoice";
        await database.Context.SaveChangesAsync();

        var result = service.ChangePaymentCount(request.Id, ExpenseSourceType.Request, 0);

        Assert.Equal(ExpenseScheduleStatus.MeaningfulPendingExpensesWouldBeLost, result.Status);
        Assert.Equal(2, await database.Context.Expenses.CountAsync(row => row.RequestId == request.Id));
        Assert.True(await database.Context.Expenses.AnyAsync(row => row.Id == meaningful.Id));
    }

    [Fact]
    public async Task CreateSubmittedRequestSchedule_CreatesPendingObligationsWithoutBankOrLedgerState()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var request = await SeedRequestAsync(database, paymentCount: 4);
        var dates = Enumerable.Range(0, 4)
            .Select(index => new DateTime(2026, 1, 1).AddMonths(index))
            .ToArray();
        var model = new CreateRequestViewModel { Id = request.Id };
        foreach (var date in dates)
        {
            model.Expenses.Add(new Models.Entities.Expenses
            {
                Amount = 250,
                Date = date,
                Description = "Scheduled",
                IsDone = true,
                BankAccountsId = 999,
                RequiresBankAccountTransaction = true,
                ReceiptAtt = string.Empty,
                ApprovalAtt = string.Empty
            });
        }
        var service = new ExpenseScheduleService(
            database.UnitOfWork,
            NullLogger<ExpenseScheduleService>.Instance);

        service.CreateSubmittedRequestSchedule(model);
        database.Context.ChangeTracker.Clear();

        var rows = await database.Context.Expenses
            .Where(expense => expense.RequestId == request.Id)
            .OrderBy(expense => expense.Date)
            .ToListAsync();
        Assert.Equal(4, rows.Count);
        Assert.Equal(4, rows.Select(row => row.Id).Distinct().Count());
        Assert.Equal(dates, rows.Select(row => row.Date));
        Assert.All(rows, row =>
        {
            Assert.Equal(250, row.Amount);
            Assert.Equal(request.Id, row.RequestId);
            Assert.False(row.IsDone);
            Assert.Null(row.BankAccountsId);
            Assert.False(row.RequiresBankAccountTransaction);
        });
        Assert.Empty(await database.Context.BankAccountTransactions
            .Where(transaction => transaction.ExpenseId != null)
            .ToListAsync());
    }

    [Fact]
    public async Task ChangePaymentCount_WhenPersistenceFails_RollsBackEntireSchedule()
    {
        var failure = new FailingSaveChangesInterceptor();
        await using var database = await SqliteTestDatabase.CreateAsync([failure]);
        var request = await SeedRequestAsync(database, paymentCount: 2);
        database.Context.Expenses.AddRange(
            TestDataBuilder.Expense(request.Id, 100, isDone: true),
            TestDataBuilder.Expense(request.Id, 0, isDone: false));
        await database.Context.SaveChangesAsync();
        failure.FailOnNextSave();
        var service = new ExpenseScheduleService(
            database.UnitOfWork,
            NullLogger<ExpenseScheduleService>.Instance);

        Assert.Throws<TestPersistenceException>(() =>
            service.ChangePaymentCount(request.Id, ExpenseSourceType.Request, 4));
        database.Context.ChangeTracker.Clear();

        var persistedRequest = await database.Context.Requests.SingleAsync(item => item.Id == request.Id);
        var rows = await database.Context.Expenses
            .Where(expense => expense.RequestId == request.Id)
            .OrderBy(expense => expense.Id)
            .ToListAsync();
        Assert.Equal(2, persistedRequest.NOOfPayment);
        Assert.Equal(2, rows.Count);
        Assert.Single(rows, row => row.IsDone);
    }

    private static async Task<Models.Entities.Request> SeedRequestAsync(
        SqliteTestDatabase database,
        int paymentCount)
    {
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var project = TestDataBuilder.Project("Expense Project");
        var supplier = TestDataBuilder.Supplier();
        var serviceType = TestDataBuilder.ServiceType();
        database.Context.AddRange(project, supplier, serviceType);
        await database.Context.SaveChangesAsync();
        var request = TestDataBuilder.Request(
            project.Id, null, supplier.Id, serviceType.Id, paymentCount);
        database.Context.Requests.Add(request);
        await database.Context.SaveChangesAsync();
        return request;
    }

    private static ExpenseScheduleService CreateService(SqliteTestDatabase database) => new(
        database.UnitOfWork,
        NullLogger<ExpenseScheduleService>.Instance);

    private static async Task<Models.Entities.SupplierContract> SeedSupplierContractAsync(
        SqliteTestDatabase database,
        int paymentCount)
    {
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var project = TestDataBuilder.Project("Supplier Expense Project");
        var supplier = TestDataBuilder.Supplier();
        database.Context.AddRange(project, supplier);
        await database.Context.SaveChangesAsync();
        var contract = TestDataBuilder.Audit(new Models.Entities.SupplierContract
        {
            SupplierId = supplier.Id,
            ProjectId = project.Id,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            Amount = 12_000,
            NOOfPayment = paymentCount,
            CopyAtt = string.Empty
        });
        database.Context.SupplierContracts.Add(contract);
        await database.Context.SaveChangesAsync();
        return contract;
    }
}
