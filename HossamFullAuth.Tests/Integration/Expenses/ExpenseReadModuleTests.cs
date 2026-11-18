using System.Net;
using HossamFullAuth.Models;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.Expenses;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Expenses;

public sealed class ExpenseReadModuleTests
{
    [Theory]
    [InlineData(null, null, HttpStatusCode.Unauthorized)]
    [InlineData("owner-expenses", ApplicationRoles.Owner, HttpStatusCode.Forbidden)]
    [InlineData("admin-expenses", ApplicationRoles.Admin, HttpStatusCode.OK)]
    [InlineData("employee-expenses", ApplicationRoles.Employee, HttpStatusCode.OK)]
    public async Task Index_EnforcesStaffAuthorization(
        string? userId,
        string? role,
        HttpStatusCode expected)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = userId is null
            ? factory.CreateUnauthenticatedClient()
            : factory.CreateAuthenticatedClient(userId, role!);

        var response = await client.GetAsync("/Expenses");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Details_OwnerDenied()
    {
        using var factory = new CustomWebApplicationFactory();
        using var owner = factory.CreateAuthenticatedClient("owner-expense-details", ApplicationRoles.Owner);

        var response = await owner.GetAsync("/Expenses/Details/1");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("/Expenses/EditExpensesForContractOrRequest")]
    [InlineData("/Expenses/ExpensesReport")]
    [InlineData("/Expenses/UnClearExpenses")]
    [InlineData("/Expenses/Delete/1")]
    public async Task LegacyMutationAndReportRoutes_AreNotExposed(string route)
    {
        using var factory = new CustomWebApplicationFactory();
        using var employee = factory.CreateAuthenticatedClient("employee-expense-routes", ApplicationRoles.Employee);

        var response = await employee.GetAsync(route);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Query_ResolvesBothSourcesScopeStatusAndFinancialSummary()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedReadScenarioAsync(database);
        var service = new ExpenseQueryService(database.Context);

        var model = await service.GetIndexAsync(new ExpenseIndexQuery());

        Assert.Equal(4, model.Summary.ExpenseCount);
        Assert.Equal(230m, model.Summary.TotalExpenses);
        Assert.Equal(130m, model.Summary.TotalPaid);
        Assert.Equal(60m, model.Summary.Outstanding);
        Assert.DoesNotContain(model.Expenses, expense => expense.Amount == seeded.AgreementValue);

        var contract = Assert.Single(model.Expenses, expense => expense.Id == seeded.ContractExpenseId);
        Assert.Equal($"SC-{seeded.ContractId}", contract.Reference);
        Assert.Equal("Supplier A", contract.SupplierName);
        Assert.Equal("Plumbing", contract.ServiceName);
        Assert.Equal("Property A", contract.ProjectName);
        Assert.Equal("A-1", contract.UnitName);
        Assert.Equal(ExpenseSourceType.SupplierContract, contract.SourceType);
        Assert.True(contract.IsPaid);

        var request = Assert.Single(model.Expenses, expense => expense.Id == seeded.RequestExpenseId);
        Assert.Equal(seeded.RequestReference, request.Reference);
        Assert.Equal("Supplier B", request.SupplierName);
        Assert.Equal("Electrical", request.ServiceName);
        Assert.Equal("Property A", request.ProjectName);
        Assert.Null(request.UnitId);
        Assert.Equal(ExpenseSourceType.Request, request.SourceType);
        Assert.False(request.IsPaid);

        var legacy = Assert.Single(model.Expenses, expense => expense.Id == seeded.LegacyExpenseId);
        Assert.Equal("Service unspecified", legacy.ServiceName);
        Assert.Null(legacy.UnitId);
        Assert.Equal(ExpenseReportingStatus.RequiresReview, legacy.Status);
        Assert.Equal("Requires Review", legacy.StatusLabel);
    }

    [Fact]
    public async Task Query_FiltersRemainServerSideAndIncludeEntireToDate()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedReadScenarioAsync(database);
        var service = new ExpenseQueryService(database.Context);

        await AssertIdsAsync(service, new ExpenseIndexQuery { SupplierId = seeded.SupplierAId },
            seeded.ContractExpenseId, seeded.LegacyExpenseId, seeded.AfterRangeExpenseId);
        await AssertIdsAsync(service, new ExpenseIndexQuery { ServiceId = seeded.PlumbingServiceId },
            seeded.ContractExpenseId, seeded.AfterRangeExpenseId);
        await AssertIdsAsync(service, new ExpenseIndexQuery { ProjectId = seeded.ProjectAId },
            seeded.ContractExpenseId, seeded.RequestExpenseId, seeded.AfterRangeExpenseId);
        await AssertIdsAsync(service, new ExpenseIndexQuery { UnitId = seeded.UnitAId },
            seeded.ContractExpenseId, seeded.AfterRangeExpenseId);
        await AssertIdsAsync(service, new ExpenseIndexQuery { Source = ExpenseSourceFilter.Request },
            seeded.RequestExpenseId);
        await AssertIdsAsync(service, new ExpenseIndexQuery { Status = ExpensePaymentStatusFilter.Pending },
            seeded.RequestExpenseId);
        await AssertIdsAsync(service, new ExpenseIndexQuery { Status = ExpensePaymentStatusFilter.Paid },
            seeded.ContractExpenseId, seeded.AfterRangeExpenseId);
        await AssertIdsAsync(service, new ExpenseIndexQuery { Status = ExpensePaymentStatusFilter.RequiresReview },
            seeded.LegacyExpenseId);
        await AssertIdsAsync(service, new ExpenseIndexQuery { Search = seeded.RequestReference },
            seeded.RequestExpenseId);
        await AssertIdsAsync(service, new ExpenseIndexQuery
        {
            FromDate = new DateTime(2026, 1, 1),
            ToDate = new DateTime(2026, 12, 31)
        }, seeded.ContractExpenseId, seeded.RequestExpenseId, seeded.LegacyExpenseId);
    }

    [Fact]
    public async Task Details_ExposesTraceWithRealRequestLink()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedReadScenarioAsync(database);
        var service = new ExpenseQueryService(database.Context);

        var contract = await service.GetDetailsAsync(seeded.ContractExpenseId);
        var request = await service.GetDetailsAsync(seeded.RequestExpenseId);

        Assert.NotNull(contract);
        Assert.Equal("Supplier A", contract.SupplierName);
        Assert.Equal("Plumbing", contract.ServiceName);
        Assert.Equal("Unit A-1", contract.Scope);
        Assert.Equal(seeded.AgreementValue, contract.AgreementValue);
        Assert.Equal(100m, contract.Amount);
        Assert.True(contract.CanOpenSource);
        Assert.True(contract.HasReceipt);

        Assert.NotNull(request);
        Assert.Equal("Whole Property", request.Scope);
        Assert.True(request.CanOpenSource);
        Assert.Null(request.AgreementValue);
    }

    [Fact]
    public async Task Index_PaginatesInDatabaseAtTwentyRows()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedReadScenarioAsync(database);
        var requestId = (await database.Context.Expenses.FindAsync(seeded.RequestExpenseId))!.RequestId!.Value;
        database.Context.Expenses.AddRange(Enumerable.Range(1, 30).Select(index =>
            Expense(null, requestId, index, false, new DateTime(2026, 7, 1).AddMinutes(index))));
        await database.Context.SaveChangesAsync();
        var service = new ExpenseQueryService(database.Context);

        var first = await service.GetIndexAsync(new ExpenseIndexQuery { Page = 1 });
        var second = await service.GetIndexAsync(new ExpenseIndexQuery { Page = 2 });

        Assert.Equal(20, first.Expenses.Count);
        Assert.Equal(14, second.Expenses.Count);
        Assert.Equal(2, first.TotalPages);
        Assert.Equal(34, first.Summary.ExpenseCount);
    }

    [Fact]
    public async Task PaidExpense_RemainsVisibleWhenSourceIsArchived()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedReadScenarioAsync(database);
        var contract = await database.Context.SupplierContracts.FindAsync(seeded.ContractId);
        contract!.IsDeleted = true;
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();
        var service = new ExpenseQueryService(database.Context);

        var index = await service.GetIndexAsync(new ExpenseIndexQuery());
        var details = await service.GetDetailsAsync(seeded.ContractExpenseId);

        Assert.Contains(index.Expenses, expense => expense.Id == seeded.ContractExpenseId && expense.SourceArchived);
        Assert.NotNull(details);
        Assert.True(details.SourceArchived);
        Assert.True(details.CanOpenSource);
    }

    [Fact]
    public async Task PaidRequestExpense_RemainsVisibleWhenRequestIsArchived()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var seeded = await SeedReadScenarioAsync(database);
        var expense = await database.Context.Expenses.FindAsync(seeded.RequestExpenseId);
        expense!.IsDone = true;
        var request = await database.Context.Requests.FindAsync(expense.RequestId);
        request!.IsDeleted = true;
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();

        var model = await new ExpenseQueryService(database.Context).GetIndexAsync(new ExpenseIndexQuery());

        Assert.Contains(model.Expenses, row => row.Id == seeded.RequestExpenseId
            && row.SourceArchived
            && row.Status == ExpenseReportingStatus.RequiresReview);
    }

    [Fact]
    public async Task AttachmentDownload_IsStaffOnlyAndCannotAcceptArbitraryStoragePaths()
    {
        using var factory = new CustomWebApplicationFactory();
        int expenseId = 0;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<Data.AppDbContext>();
            await TestDataBuilder.SeedAuditUserAsync(context);
            var project = TestDataBuilder.Project("Attachment Property");
            var supplier = TestDataBuilder.Supplier();
            var serviceType = TestDataBuilder.ServiceType();
            context.AddRange(project, supplier, serviceType);
            await context.SaveChangesAsync();
            var request = TestDataBuilder.Request(project.Id, null, supplier.Id, serviceType.Id);
            context.Requests.Add(request);
            await context.SaveChangesAsync();
            var fileStorage = scope.ServiceProvider.GetRequiredService<IFileStorageService>();
            await using var stream = new MemoryStream([1, 2, 3, 4]);
            var formFile = new FormFile(stream, 0, stream.Length, "receipt", "receipt.pdf");
            var key = fileStorage.Save(formFile, "expenses");
            var expense = TestDataBuilder.Expense(request.Id, 10, true);
            expense.ReceiptAtt = key;
            context.Expenses.Add(expense);
            await context.SaveChangesAsync();
            expenseId = expense.Id;
        }

        using var employee = factory.CreateAuthenticatedClient("employee-expense-file", ApplicationRoles.Employee);
        using var owner = factory.CreateAuthenticatedClient("owner-expense-file", ApplicationRoles.Owner);
        using var anonymous = factory.CreateUnauthenticatedClient();

        Assert.Equal(HttpStatusCode.OK,
            (await employee.GetAsync($"/Expenses/{expenseId}/Attachments/receipt")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await owner.GetAsync($"/Expenses/{expenseId}/Attachments/receipt")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync($"/Expenses/{expenseId}/Attachments/receipt")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await employee.GetAsync($"/Expenses/{expenseId}/Attachments/not-a-type")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await employee.GetAsync($"/Expenses/{expenseId + 999}/Attachments/receipt")).StatusCode);
    }

    [Fact]
    public void DashboardNavigation_ExposesExpensesToStaffButNotOwnerShell()
    {
        Assert.Contains(
            DashboardNavigation.Create("Expenses"),
            item => item.Controller == "Expenses" && item.IsActive == true);
        Assert.DoesNotContain(
            DashboardNavigation.CreateOwnerShell("Owner").Navigation,
            item => item.Controller == "Expenses");
    }

    private static async Task AssertIdsAsync(
        ExpenseQueryService service,
        ExpenseIndexQuery query,
        params int[] expectedIds)
    {
        var result = await service.GetIndexAsync(query);
        Assert.Equal(expectedIds.Order(), result.Expenses.Select(expense => expense.Id).Order());
    }

    private static async Task<ReadScenario> SeedReadScenarioAsync(SqliteTestDatabase database)
    {
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var owner = TestDataBuilder.Owner(null!, "Expense Read Owner");
        owner.ApplicationUserId = null;
        var projectA = TestDataBuilder.Project("Property A");
        var projectB = TestDataBuilder.Project("Property B");
        var supplierA = Supplier("Supplier A");
        var supplierB = Supplier("Supplier B");
        var plumbing = TestDataBuilder.Audit(new TypeOfService { Name = "Plumbing" });
        var electrical = TestDataBuilder.Audit(new TypeOfService { Name = "Electrical" });
        database.Context.AddRange(owner, projectA, projectB, supplierA, supplierB, plumbing, electrical);
        await database.Context.SaveChangesAsync();
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Expense Read Account",
            AccountValue = 1_000m
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();
        projectA.BankAccountsId = account.Id;
        await database.Context.SaveChangesAsync();
        var unitA = TestDataBuilder.Unit(projectA.Id, "A-1");
        database.Context.Units.Add(unitA);
        await database.Context.SaveChangesAsync();

        const decimal agreementValue = 99_999m;
        var contract = TestDataBuilder.Audit(new SupplierContract
        {
            SupplierId = supplierA.Id,
            ProjectId = projectA.Id,
            UnitId = unitA.Id,
            TypeOfServiceId = plumbing.Id,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            Amount = agreementValue,
            NOOfPayment = 1,
            CopyAtt = string.Empty
        });
        var legacyContract = TestDataBuilder.Audit(new SupplierContract
        {
            SupplierId = supplierA.Id,
            ProjectId = projectB.Id,
            TypeOfServiceId = null,
            StartDate = new DateTime(2025, 1, 1),
            EndDate = new DateTime(2025, 12, 31),
            Amount = 5_000m,
            NOOfPayment = 1,
            CopyAtt = string.Empty
        });
        var request = TestDataBuilder.Request(projectA.Id, null, supplierB.Id, electrical.Id);
        database.Context.AddRange(contract, legacyContract, request);
        await database.Context.SaveChangesAsync();

        var contractExpense = Expense(contract.Id, null, 100m, true, new DateTime(2026, 1, 1, 8, 30, 0));
        contractExpense.ReceiptAtt = "expenses/receipt.pdf";
        var requestExpense = Expense(null, request.Id, 60m, false, new DateTime(2026, 12, 31, 23, 59, 59));
        var legacyExpense = Expense(legacyContract.Id, null, 40m, true, new DateTime(2026, 6, 1));
        var afterRange = Expense(contract.Id, null, 30m, true, new DateTime(2027, 1, 1));
        database.Context.Expenses.AddRange(contractExpense, requestExpense, legacyExpense, afterRange);
        await database.Context.SaveChangesAsync();
        await AddPaymentPostingAsync(database, account, contractExpense);
        await AddPaymentPostingAsync(database, account, afterRange);

        return new ReadScenario(
            projectA.Id,
            unitA.Id,
            supplierA.Id,
            plumbing.Id,
            contract.Id,
            contractExpense.Id,
            requestExpense.Id,
            legacyExpense.Id,
            afterRange.Id,
            request.UniqueColm,
            agreementValue);
    }

    private static Supplier Supplier(string name)
    {
        var supplier = TestDataBuilder.Supplier();
        supplier.Name = name;
        return supplier;
    }

    private static Models.Entities.Expenses Expense(
        int? supplierContractId,
        int? requestId,
        decimal amount,
        bool isPaid,
        DateTime date) => TestDataBuilder.Audit(new Models.Entities.Expenses
    {
        SupplierContractId = supplierContractId,
        RequestId = requestId,
        Amount = amount,
        IsDone = isPaid,
        Date = date,
        Description = "Read module expense",
        ReceiptAtt = string.Empty,
        ApprovalAtt = string.Empty
    });

    private static async Task AddPaymentPostingAsync(
        SqliteTestDatabase database,
        BankAccounts account,
        Models.Entities.Expenses expense)
    {
        var balanceBefore = account.AccountValue;
        account.AccountValue -= expense.Amount;
        expense.BankAccountsId = account.Id;
        expense.RequiresBankAccountTransaction = true;
        database.Context.BankAccountTransactions.Add(TestDataBuilder.Audit(new BankAccountTransaction
        {
            BankAccountId = account.Id,
            ExpenseId = expense.Id,
            TransactionType = BankAccountTransactionType.ExpensePayment,
            Direction = BankAccountTransactionDirection.Debit,
            Amount = expense.Amount,
            BalanceBefore = balanceBefore,
            BalanceAfter = account.AccountValue,
            TransactionDate = expense.Date,
            Description = $"Expense #{expense.Id} payment"
        }));
        await database.Context.SaveChangesAsync();
    }

    private sealed record ReadScenario(
        int ProjectAId,
        int UnitAId,
        int SupplierAId,
        int PlumbingServiceId,
        int ContractId,
        int ContractExpenseId,
        int RequestExpenseId,
        int LegacyExpenseId,
        int AfterRangeExpenseId,
        string RequestReference,
        decimal AgreementValue);
}
