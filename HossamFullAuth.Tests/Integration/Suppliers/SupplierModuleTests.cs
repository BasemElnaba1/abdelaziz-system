using System.ComponentModel.DataAnnotations;
using System.Net;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Supplier;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Supplier;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Suppliers;

public sealed class SupplierModuleTests
{
    [Fact]
    public async Task SupplierQuickCreate_ReturnsValidationPartialAndCreatedSelection()
    {
        using var factory = new CustomWebApplicationFactory();
        var serviceId = 0;
        await factory.WithDbContextAsync(async db => {
            await TestDataBuilder.SeedAuditUserAsync(db);
            var service = TestDataBuilder.ServiceType(); db.Add(service); await db.SaveChangesAsync(); serviceId = service.Id;
        });
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var contractPage = await client.GetStringAsync("/SupplierContract/Create");
        Assert.Contains("data-app-modal-open=\"supplierCreateModal\"", contractPage);
        Assert.Contains("supplier-contract-create.js", contractPage);
        client.DefaultRequestHeaders.Add("X-Requested-With", "XMLHttpRequest");
        var html = await client.GetStringAsync("/Supplier/Create");
        Assert.Contains("data-supplier-create-form", html);
        Assert.DoesNotContain("<html", html);
        var token = System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Match(html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        var data = new Dictionary<string,string> { ["__RequestVerificationToken"] = token,
            ["Name"] = "Quick supplier", ["PhoneNumber"] = "12345" };
        var invalid = await client.PostAsync("/Supplier/Create", new FormUrlEncodedContent(data));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        Assert.Contains("Quick supplier", await invalid.Content.ReadAsStringAsync());
        data["SelectedServiceTypeIds"] = serviceId.ToString();
        var response = await client.PostAsync("/Supplier/Create", new FormUrlEncodedContent(data));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var id = json.RootElement.GetProperty("supplierId").GetInt32();
        Assert.Equal("Quick supplier", json.RootElement.GetProperty("supplierName").GetString());
        Assert.Contains(serviceId.ToString(), await client.GetStringAsync($"/SupplierContract/Services?supplierId={id}"));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/Supplier/Create", new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        await factory.WithDbContextAsync(async db => Assert.Equal("Quick supplier", (await db.Suppliers.FindAsync(id))!.Name));
    }

    [Theory]
    [InlineData(ApplicationRoles.Admin)]
    [InlineData(ApplicationRoles.Employee)]
    public async Task Staff_CanAccessSupplierModule(string role)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient($"{role}-supplier-user", role);

        var response = await client.GetAsync("/Supplier");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AnonymousAndOwner_CannotAccessSupplierModule()
    {
        using var factory = new CustomWebApplicationFactory();
        using var anonymous = factory.CreateUnauthenticatedClient();
        using var owner = factory.CreateAuthenticatedClient("supplier-owner", ApplicationRoles.Owner);

        var anonymousResponse = await anonymous.GetAsync("/Supplier");
        var ownerResponse = await owner.GetAsync("/Supplier");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ownerResponse.StatusCode);
    }

    [Fact]
    public async Task CreateValidSupplier_PersistsSupplierAndServices()
    {
        await using var database = await CreateDatabaseAsync();
        var serviceType = TestDataBuilder.ServiceType();
        database.Context.TypeOfServices.Add(serviceType);
        await database.Context.SaveChangesAsync();
        var manager = CreateManager(database);

        var result = await manager.CreateAsync(ValidCreateModel(serviceType.Id));

        Assert.True(result.Succeeded);
        var supplier = await database.Context.Suppliers.SingleAsync(item => item.Id == result.SupplierId);
        Assert.Equal("Modern Supplier", supplier.Name);
        Assert.Equal("Test Bank", supplier.BankName);
        Assert.True(await database.Context.SupplierServices.AnyAsync(link =>
            link.SupplierId == supplier.Id && link.TypeOfServiceId == serviceType.Id));
    }

    [Fact]
    public void InvalidSupplierModel_IsRejectedBeforePersistence()
    {
        var model = new CreateSupplierViewModel
        {
            Name = string.Empty,
            PhoneNumber = string.Empty,
            Email = "not-an-email",
            SelectedServiceTypeIds = []
        };
        var validation = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(model, new ValidationContext(model), validation, true);

        Assert.False(valid);
        Assert.Contains(validation, result => result.MemberNames.Contains(nameof(model.Name)));
        Assert.Contains(validation, result => result.MemberNames.Contains(nameof(model.SelectedServiceTypeIds)));
    }

    [Fact]
    public async Task EditSupplier_UpdatesProfileAndServicesWithoutTouchingHistory()
    {
        await using var database = await CreateDatabaseAsync();
        var firstService = TestDataBuilder.ServiceType();
        var secondService = TestDataBuilder.Audit(new TypeOfService { Name = "Cleaning" });
        var supplier = TestDataBuilder.Supplier();
        database.Context.AddRange(firstService, secondService, supplier);
        await database.Context.SaveChangesAsync();
        database.Context.SupplierServices.Add(TestDataBuilder.Audit(new SupplierServices
        {
            SupplierId = supplier.Id,
            TypeOfServiceId = firstService.Id
        }));
        await database.Context.SaveChangesAsync();
        var manager = CreateManager(database);

        var result = await manager.EditAsync(new EditSupplierViewModel
        {
            Id = supplier.Id,
            Name = "Updated Supplier",
            PhoneNumber = "555-0100",
            Email = "updated@example.test",
            BankName = "Updated Bank",
            SelectedServiceTypeIds = [secondService.Id]
        });

        database.Context.ChangeTracker.Clear();
        Assert.True(result.Succeeded);
        Assert.Equal("Updated Supplier", (await database.Context.Suppliers.FindAsync(supplier.Id))!.Name);
        var links = await database.Context.SupplierServices.Where(link => link.SupplierId == supplier.Id).ToListAsync();
        Assert.Single(links, link => !link.IsDeleted);
        Assert.Equal(secondService.Id, links.Single(link => !link.IsDeleted).TypeOfServiceId);
        Assert.True(links.Single(link => link.TypeOfServiceId == firstService.Id).IsDeleted);
    }

    [Fact]
    public async Task EditSupplier_ReaddingRemovedService_RestoresLinkWithoutCreatingDuplicate()
    {
        await using var database = await CreateDatabaseAsync();
        var serviceType = TestDataBuilder.ServiceType();
        var supplier = TestDataBuilder.Supplier();
        database.Context.AddRange(serviceType, supplier);
        await database.Context.SaveChangesAsync();
        var removedLink = TestDataBuilder.Audit(new SupplierServices
        {
            SupplierId = supplier.Id,
            TypeOfServiceId = serviceType.Id,
            IsDeleted = true
        });
        database.Context.SupplierServices.Add(removedLink);
        await database.Context.SaveChangesAsync();

        var result = await CreateManager(database).EditAsync(new EditSupplierViewModel
        {
            Id = supplier.Id,
            Name = supplier.Name,
            PhoneNumber = supplier.PhoneNumber,
            PhoneNumber2 = supplier.PhoneNumber2,
            Email = supplier.Email,
            Address = supplier.Address,
            BankName = supplier.BankName,
            AccNO = supplier.AccNO,
            SelectedServiceTypeIds = [serviceType.Id]
        });

        database.Context.ChangeTracker.Clear();
        var links = await database.Context.SupplierServices
            .Where(link => link.SupplierId == supplier.Id && link.TypeOfServiceId == serviceType.Id)
            .ToListAsync();
        Assert.True(result.Succeeded);
        Assert.Single(links);
        Assert.False(links[0].IsDeleted);
    }

    [Fact]
    public async Task EditModel_LoadsExistingSelectedServicesAndAllActiveOptions()
    {
        await using var database = await CreateDatabaseAsync();
        var assigned = TestDataBuilder.ServiceType();
        var available = TestDataBuilder.Audit(new TypeOfService { Name = "Cleaning" });
        var supplier = TestDataBuilder.Supplier();
        database.Context.AddRange(assigned, available, supplier);
        await database.Context.SaveChangesAsync();
        database.Context.SupplierServices.Add(TestDataBuilder.Audit(new SupplierServices
        {
            SupplierId = supplier.Id,
            TypeOfServiceId = assigned.Id
        }));
        await database.Context.SaveChangesAsync();

        var model = await CreateManager(database).GetEditAsync(supplier.Id);

        Assert.NotNull(model);
        Assert.Equal([assigned.Id], model.SelectedServiceTypeIds);
        Assert.Equal([assigned.Id, available.Id], model.ServiceOptions.Select(option => option.Id).Order().ToArray());
    }

    [Fact]
    public async Task SoftDeleteSupplier_CalledTwice_DoesNotRestoreAndListingExcludesIt()
    {
        await using var database = await CreateDatabaseAsync();
        var supplier = TestDataBuilder.Supplier();
        database.Context.Suppliers.Add(supplier);
        await database.Context.SaveChangesAsync();
        var manager = CreateManager(database);

        var first = manager.Delete(supplier.Id);
        var second = manager.Delete(supplier.Id);
        database.Context.ChangeTracker.Clear();
        var list = await manager.GetIndexAsync(null, null);

        Assert.True(first.Succeeded);
        Assert.False(second.Succeeded);
        Assert.True(await database.Context.Suppliers.IgnoreQueryFilters()
            .Where(item => item.Id == supplier.Id).Select(item => item.IsDeleted).SingleAsync());
        Assert.DoesNotContain(list.Suppliers, item => item.Id == supplier.Id);
    }

    [Fact]
    public async Task SupplierWithNoContractsOrExpenses_RendersZeroSummary()
    {
        await using var database = await CreateDatabaseAsync();
        var supplier = TestDataBuilder.Supplier();
        database.Context.Suppliers.Add(supplier);
        await database.Context.SaveChangesAsync();

        var details = await CreateManager(database).GetDetailsAsync(supplier.Id);

        Assert.NotNull(details);
        Assert.Empty(details.Contracts);
        Assert.Empty(details.Expenses);
        Assert.Equal(0m, details.TotalExpenses);
        Assert.Equal(0m, details.TotalPaid);
        Assert.Equal(0m, details.OutstandingAmount);
    }

    [Fact]
    public async Task SupplierDetails_LoadsContractsAndExpenses_WithoutDoubleCounting()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedSupplierHistoryAsync(database);

        var details = await CreateManager(database).GetDetailsAsync(seeded.SupplierId);

        Assert.NotNull(details);
        Assert.Single(details.Contracts);
        Assert.Equal(3, details.Expenses.Count);
        Assert.Equal(350m, details.TotalExpenses);
        Assert.Equal(300m, details.TotalPaid);
        Assert.Equal(50m, details.OutstandingAmount);
        Assert.Equal(2_000m, details.TotalAgreementValue);
        Assert.NotEqual(details.TotalAgreementValue, details.TotalExpenses);
        Assert.Equal(1, details.PropertiesWorkedOn);
        Assert.Equal(1, details.UnitsWorkedOn);
        Assert.Contains(details.WorkedLocations, location => location.ProjectId == seeded.ProjectId);
        Assert.DoesNotContain(details.Expenses, expense => expense.Amount is 500m or 999m);
    }

    [Fact]
    public async Task SupplierDetails_DateFilter_AppliesOnlyToExpenseRowsAndExpenseTotals()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedSupplierHistoryAsync(database);

        var details = await CreateManager(database).GetDetailsAsync(
            seeded.SupplierId,
            new DateTime(2026, 4, 1),
            new DateTime(2026, 4, 30));

        Assert.NotNull(details);
        Assert.True(details.IsExpenseFilterApplied);
        Assert.Equal(2, details.Expenses.Count);
        Assert.Equal(150m, details.TotalExpenses);
        Assert.Equal(100m, details.TotalPaid);
        Assert.Equal(50m, details.OutstandingAmount);
        Assert.Equal(2_000m, details.TotalAgreementValue);
        Assert.Single(details.Contracts);
        Assert.All(details.Expenses, expense => Assert.NotNull(expense.RequestId));
        Assert.All(details.Expenses, expense => Assert.False(string.IsNullOrWhiteSpace(expense.RequestReference)));
    }

    [Fact]
    public async Task SupplierDetails_ExcludesDeletedAndUnrelatedRecords()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedSupplierHistoryAsync(database);

        var details = await CreateManager(database).GetDetailsAsync(seeded.SupplierId);

        Assert.NotNull(details);
        Assert.All(details.Expenses, expense => Assert.NotEqual(999m, expense.Amount));
        Assert.All(details.Expenses, expense => Assert.NotEqual(500m, expense.Amount));
        Assert.Equal(350m, details.Expenses.Sum(expense => expense.Amount));
    }

    private static SupplierManagerServices CreateManager(SqliteTestDatabase database)
    {
        var queries = new SupplierQueryService(database.Context);
        return new SupplierManagerServices(
            database.UnitOfWork,
            queries,
            NullLogger<SupplierManagerServices>.Instance);
    }

    private static async Task<SqliteTestDatabase> CreateDatabaseAsync()
    {
        var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        return database;
    }

    private static CreateSupplierViewModel ValidCreateModel(int serviceTypeId) => new()
    {
        Name = "Modern Supplier",
        PhoneNumber = "555-0101",
        PhoneNumber2 = "555-0102",
        Email = "modern@example.test",
        Address = "Test address",
        BankName = "Test Bank",
        AccNO = "ACC-1",
        SelectedServiceTypeIds = [serviceTypeId]
    };

    private static async Task<SupplierHistoryIds> SeedSupplierHistoryAsync(SqliteTestDatabase database)
    {
        var supplier = TestDataBuilder.Supplier();
        var otherSupplier = TestDataBuilder.Supplier();
        otherSupplier.Name = "Other Supplier";
        otherSupplier.Email = "other-supplier@example.test";
        var serviceType = TestDataBuilder.ServiceType();
        var project = TestDataBuilder.Project("Supplier Project");
        database.Context.AddRange(supplier, otherSupplier, serviceType, project);
        await database.Context.SaveChangesAsync();
        var unit = TestDataBuilder.Unit(project.Id, "SUP-1");
        database.Context.Units.Add(unit);
        await database.Context.SaveChangesAsync();

        var request = TestDataBuilder.Request(project.Id, unit.Id, supplier.Id, serviceType.Id);
        var otherRequest = TestDataBuilder.Request(project.Id, unit.Id, otherSupplier.Id, serviceType.Id);
        var supplierContract = TestDataBuilder.Audit(new SupplierContract
        {
            SupplierId = supplier.Id,
            ProjectId = project.Id,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            Amount = 2_000m,
            NOOfPayment = 2,
            CopyAtt = string.Empty,
            IsClosed = false
        });
        database.Context.AddRange(request, otherRequest, supplierContract);
        await database.Context.SaveChangesAsync();

        var requestPaid = TestDataBuilder.Expense(request.Id, 100m, true);
        var requestPending = TestDataBuilder.Expense(request.Id, 50m, false);
        var contractPaid = TestDataBuilder.Audit(new HossamFullAuth.Models.Entities.Expenses
        {
            SupplierContractId = supplierContract.Id,
            Amount = 200m,
            Date = new DateTime(2026, 5, 1),
            IsDone = true,
            ReceiptAtt = string.Empty,
            ApprovalAtt = string.Empty,
            Description = "Contract expense"
        });
        var unrelated = TestDataBuilder.Expense(otherRequest.Id, 999m, true);
        var deleted = TestDataBuilder.Expense(request.Id, 500m, true);
        deleted.IsDeleted = true;
        database.Context.AddRange(requestPaid, requestPending, contractPaid, unrelated, deleted);
        await database.Context.SaveChangesAsync();
        await AddPaymentPostingAsync(database, requestPaid);
        await AddPaymentPostingAsync(database, contractPaid);
        database.Context.ChangeTracker.Clear();
        return new SupplierHistoryIds(supplier.Id, project.Id);
    }

    private static async Task AddPaymentPostingAsync(
        SqliteTestDatabase database,
        HossamFullAuth.Models.Entities.Expenses expense)
    {
        var owner = TestDataBuilder.Owner(null!, $"Supplier Expense Owner {expense.Id}");
        owner.ApplicationUserId = null;
        database.Context.Owners.Add(owner);
        await database.Context.SaveChangesAsync();
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = $"Supplier Expense Account {expense.Id}",
            AccountValue = 1_000m
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();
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

    private sealed record SupplierHistoryIds(int SupplierId, int ProjectId);
}
