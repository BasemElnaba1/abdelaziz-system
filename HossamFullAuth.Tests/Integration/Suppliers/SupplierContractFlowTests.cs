using System.Net;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Controllers.SupplierContract;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.Services.Report;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.Supplier;
using HossamFullAuth.Services.SupplierContract;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.Report;
using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.Supplier;
using HossamFullAuth.ViewModels.SupplierContractViewModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Tests.Integration.Suppliers;

public sealed class SupplierContractFlowTests
{
    [Fact]
    public async Task CreateContract_MapsEachInstallmentToPendingExpense_WithoutPostingMoney()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var model = ValidContract(seeded, false);
        model.Payments[0].Amount = 1000.01m;
        model.Payments[2].Amount = 6999.99m;
        var result = await CreateContractManager(database).CreateAsync(model);
        Assert.True(result.Succeeded, result.Error);
        database.Context.ChangeTracker.Clear();
        var expenses = await database.Context.Expenses.OrderBy(e => e.Id).ToListAsync();
        Assert.Equal(model.Amount, expenses.Sum(e => e.Amount));
        for (var i = 0; i < expenses.Count; i++)
        {
            var expense = expenses[i]; var input = model.Payments[i];
            Assert.Equal(input.Amount, expense.Amount);
            Assert.Equal(input.DueDate, expense.DueDate);
            Assert.Equal(input.BankName, expense.BankName);
            Assert.Equal(input.BankAccountNumber, expense.BankAccountNumber);
            Assert.Equal(input.ChequeNumber, expense.ChequeNumber);
            Assert.False(expense.IsDone);
            Assert.False(expense.RequiresBankAccountTransaction);
            Assert.Null(expense.BankAccountsId);
            Assert.Equal(result.ContractId, expense.SupplierContractId);
        }
        Assert.Empty(await database.Context.BankAccountTransactions.ToListAsync());
        var query = new ExpenseQueryService(database.Context);
        var detail = await query.GetDetailsAsync(expenses[0].Id);
        Assert.Equal(model.Payments[0].BankAccountNumber, detail!.BankAccountNumber);
        var edit = await query.GetEditPageAsync(expenses[0].Id);
        edit!.Form.BankName = "Changed bank";
        edit.Form.BankAccountNumber = "00001234";
        edit.Form.ChequeNumber = "000077";
        edit.Form.DueDate = new DateTime(2026, 5, 15);
        var operations = new ExpenseOperationsService(database.UnitOfWork, new FakeFileStorageService(), NullLogger<ExpenseOperationsService>.Instance);
        Assert.True(operations.Edit(edit.Form).Succeeded);
        database.Context.ChangeTracker.Clear();
        detail = await query.GetDetailsAsync(expenses[0].Id);
        Assert.Equal("Changed bank", detail!.BankName);
        Assert.Equal("00001234", detail.BankAccountNumber);
        Assert.Equal("000077", detail.ChequeNumber);
        Assert.Equal(new DateTime(2026, 5, 15), detail.DueDate);
        var tracked = await database.Context.Expenses.FindAsync(expenses[0].Id);
        var account = await AddPaymentPostingAsync(database, tracked!);
        var paidEdit = (await query.GetEditPageAsync(tracked!.Id))!.Form;
        paidEdit.BankName = "Must not change";
        Assert.False(operations.Edit(paidEdit).Succeeded);
        await AddReversalPostingAsync(database, account, tracked);
        var reversedEdit = (await query.GetEditPageAsync(tracked.Id))!.Form;
        reversedEdit.ChequeNumber = "Must not change";
        Assert.False(operations.Edit(reversedEdit).Succeeded);
        database.Context.ChangeTracker.Clear();
        Assert.Equal("000077", (await database.Context.Expenses.FindAsync(tracked.Id))!.ChequeNumber);
    }

    [Theory]
    [InlineData("total")]
    [InlineData("missing")]
    [InlineData("count")]
    [InlineData("negative")]
    [InlineData("precision")]
    [InlineData("date")]
    [InlineData("bank-length")]
    public async Task CreateContract_RejectsInvalidInstallmentsWithoutSaving(string invalid)
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var model = ValidContract(seeded, false);
        switch (invalid)
        {
            case "total": model.Payments[0].Amount += .01m; break;
            case "missing": model.Payments.Clear(); break;
            case "count": model.Payments.RemoveAt(0); break;
            case "negative": model.Payments[0].Amount = -1; break;
            case "precision": model.Payments[0].Amount += .001m; break;
            case "date": model.Payments[0].DueDate = default; break;
            case "bank-length": model.Payments[0].BankAccountNumber = new string('1', 101); break;
        }
        Assert.False((await CreateContractManager(database).CreateAsync(model)).Succeeded);
        Assert.Empty(await database.Context.SupplierContracts.ToListAsync());
        Assert.Empty(await database.Context.Expenses.ToListAsync());
        Assert.Empty(await database.Context.BankAccountTransactions.ToListAsync());
    }

    [Fact]
    public async Task CreateSupplier_WithMultipleServices_PersistsNormalizedLinks()
    {
        await using var database = await CreateDatabaseAsync();
        var plumbing = TestDataBuilder.ServiceType();
        var electrical = TestDataBuilder.Audit(new TypeOfService { Name = "Electrical" });
        database.Context.AddRange(plumbing, electrical);
        await database.Context.SaveChangesAsync();
        var supplierManager = new SupplierManagerServices(
            database.UnitOfWork,
            new SupplierQueryService(database.Context),
            NullLogger<SupplierManagerServices>.Instance);

        var result = await supplierManager.CreateAsync(new CreateSupplierViewModel
        {
            Name = "Multi Service Supplier",
            PhoneNumber = "555-1000",
            SelectedServiceTypeIds = [plumbing.Id, electrical.Id]
        });

        Assert.True(result.Succeeded);
        var serviceIds = await database.Context.SupplierServices
            .Where(link => link.SupplierId == result.SupplierId && !link.IsDeleted)
            .Select(link => link.TypeOfServiceId)
            .OrderBy(id => id)
            .ToListAsync();
        Assert.Equal(new[] { plumbing.Id, electrical.Id }.OrderBy(id => id), serviceIds);
    }

    [Fact]
    public async Task CreateContract_WithSupplierService_CreatesWholePropertyContractAndPendingSchedule()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var manager = CreateContractManager(database);

        var result = await manager.CreateAsync(ValidContract(seeded, unitSpecific: false));

        Assert.True(result.Succeeded);
        var contract = await database.Context.SupplierContracts.SingleAsync(item => item.Id == result.ContractId);
        Assert.Equal(seeded.ServiceId, contract.TypeOfServiceId);
        Assert.Null(contract.UnitId);
        var expenses = await database.Context.Expenses
            .Where(expense => expense.SupplierContractId == contract.Id)
            .ToListAsync();
        Assert.Equal(3, expenses.Count);
        Assert.Equal(3, expenses.Select(expense => expense.Id).Distinct().Count());
        Assert.All(expenses, expense =>
        {
            Assert.Equal(4000m, expense.Amount);
            Assert.False(expense.IsDone);
        });
    }

    [Fact]
    public async Task CreateContract_WithUnitInProperty_PersistsUnitScope()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);

        var result = await CreateContractManager(database)
            .CreateAsync(ValidContract(seeded, unitSpecific: true));

        Assert.True(result.Succeeded);
        Assert.Equal(seeded.UnitId, await database.Context.SupplierContracts
            .Where(contract => contract.Id == result.ContractId)
            .Select(contract => contract.UnitId)
            .SingleAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateContract_RejectsServiceNotProvidedOrMissing(bool useMissingService)
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var unrelated = TestDataBuilder.Audit(new TypeOfService { Name = "Unrelated" });
        database.Context.TypeOfServices.Add(unrelated);
        await database.Context.SaveChangesAsync();
        var model = ValidContract(seeded, unitSpecific: false);
        model.TypeOfServiceId = useMissingService ? int.MaxValue : unrelated.Id;

        var result = await CreateContractManager(database).CreateAsync(model);

        Assert.False(result.Succeeded);
        Assert.Contains("not provided", result.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await database.Context.SupplierContracts.ToListAsync());
    }

    [Fact]
    public async Task CreateContract_RejectsUnitFromAnotherProperty()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var otherProject = TestDataBuilder.Project("Other Property");
        database.Context.Projects.Add(otherProject);
        await database.Context.SaveChangesAsync();
        var otherUnit = TestDataBuilder.Unit(otherProject.Id, "OTHER-1");
        database.Context.Units.Add(otherUnit);
        await database.Context.SaveChangesAsync();
        var model = ValidContract(seeded, unitSpecific: true);
        model.UnitId = otherUnit.Id;

        var result = await CreateContractManager(database).CreateAsync(model);

        Assert.False(result.Succeeded);
        Assert.Contains("does not belong", result.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await database.Context.SupplierContracts.ToListAsync());
    }

    [Fact]
    public async Task CreateContract_WhenScheduleFails_RollsBackContract()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var manager = CreateContractManager(database, new FailingExpenseSchedule());

        var result = await manager.CreateAsync(ValidContract(seeded, unitSpecific: false));

        Assert.False(result.Succeeded);
        Assert.Empty(await database.Context.SupplierContracts.ToListAsync());
        Assert.Empty(await database.Context.Expenses.ToListAsync());
    }

    [Fact]
    public async Task CreatePage_WithPreselectedSupplier_LoadsOnlyThatSuppliersServices()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var unrelatedService = TestDataBuilder.Audit(new TypeOfService { Name = "Unrelated Service" });
        database.Context.TypeOfServices.Add(unrelatedService);
        await database.Context.SaveChangesAsync();
        var queries = new SupplierContractQueryService(database.Context);

        var valid = await queries.GetCreateAsync(seeded.SupplierId);
        var invalid = await queries.GetCreateAsync(int.MaxValue);

        Assert.Equal(seeded.SupplierId, valid.SupplierId);
        Assert.True(valid.SupplierIsPreselected);
        var offered = Assert.Single(valid.ServiceOptions);
        Assert.Equal(seeded.ServiceId, offered.Id);
        Assert.DoesNotContain(valid.ServiceOptions, option => option.Id == unrelatedService.Id);
        Assert.Equal(0, invalid.SupplierId);
        Assert.False(invalid.SupplierIsPreselected);
        Assert.Empty(invalid.ServiceOptions);
    }

    [Fact]
    public async Task LegacyContract_WithNullService_RemainsReadableWithExplicitLabel()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var legacy = TestDataBuilder.Audit(new SupplierContract
        {
            SupplierId = seeded.SupplierId,
            ProjectId = seeded.ProjectId,
            TypeOfServiceId = null,
            UnitId = null,
            StartDate = new DateTime(2024, 1, 1),
            EndDate = new DateTime(2024, 12, 31),
            Amount = 1_000m,
            NOOfPayment = 1,
            CopyAtt = string.Empty
        });
        database.Context.SupplierContracts.Add(legacy);
        await database.Context.SaveChangesAsync();

        var details = await new SupplierContractQueryService(database.Context).GetDetailsAsync(legacy.Id);

        Assert.NotNull(details);
        Assert.Equal("Legacy service unspecified", details.ServiceName);
        Assert.Equal("SC-" + legacy.Id, details.Reference);
    }

    [Fact]
    public async Task ArchivedContract_RemainsVisibleWithPaidExpenseHistory()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var created = await CreateContractManager(database)
            .CreateAsync(ValidContract(seeded, unitSpecific: false));
        var schedule = await database.Context.Expenses
            .Where(expense => expense.SupplierContractId == created.ContractId)
            .OrderBy(expense => expense.Id)
            .ToListAsync();
        schedule[0].Amount = 400m;
        schedule[0].IsDone = true;
        schedule[1].Amount = 250m;
        await database.Context.SaveChangesAsync();
        await AddPaymentPostingAsync(database, schedule[0]);

        var deleted = CreateContractManager(database).Delete(created.ContractId!.Value);
        database.Context.ChangeTracker.Clear();
        var contract = await new SupplierContractQueryService(database.Context)
            .GetDetailsAsync(created.ContractId.Value);
        var supplier = await new SupplierQueryService(database.Context)
            .GetDetailsAsync(seeded.SupplierId);
        var expense = await new ExpenseQueryService(database.Context)
            .GetDetailsAsync(schedule[0].Id);

        Assert.True(deleted.Succeeded);
        Assert.NotNull(contract);
        Assert.True(contract.IsArchived);
        Assert.Equal("Whole Property", contract.Scope);
        var paid = Assert.Single(contract.Expenses);
        Assert.True(paid.IsPaid);
        Assert.Equal(400m, contract.TotalExpenses);
        Assert.Equal(400m, contract.TotalPaid);
        Assert.Equal(0m, contract.Outstanding);
        Assert.NotNull(supplier);
        Assert.Contains(supplier.Contracts, row => row.Id == created.ContractId && row.IsArchived);
        Assert.Equal(400m, supplier.TotalExpenses);
        Assert.NotNull(expense);
        Assert.True(expense.SourceArchived);
        Assert.True(expense.CanOpenSource);
    }

    [Fact]
    public async Task EditLegacyContract_PreservesNullServiceAndRejectsRetroactiveAssignment()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var legacy = TestDataBuilder.Audit(new SupplierContract
        {
            SupplierId = seeded.SupplierId,
            ProjectId = seeded.ProjectId,
            TypeOfServiceId = null,
            StartDate = new DateTime(2024, 1, 1),
            EndDate = new DateTime(2024, 12, 31),
            Amount = 1_000m,
            NOOfPayment = 1,
            CopyAtt = string.Empty
        });
        database.Context.SupplierContracts.Add(legacy);
        await database.Context.SaveChangesAsync();
        var manager = CreateContractManager(database);
        var attemptedAssignment = await manager.EditAsync(new EditSupplierContractPageViewModel
        {
            Id = legacy.Id,
            SupplierId = seeded.SupplierId,
            ProjectId = seeded.ProjectId,
            TypeOfServiceId = seeded.ServiceId,
            StartDate = legacy.StartDate,
            EndDate = legacy.EndDate,
            Amount = legacy.Amount,
            NumberOfPayments = legacy.NOOfPayment
        });

        Assert.False(attemptedAssignment.Succeeded);
        database.Context.ChangeTracker.Clear();
        Assert.Null(await database.Context.SupplierContracts
            .Where(contract => contract.Id == legacy.Id)
            .Select(contract => contract.TypeOfServiceId)
            .SingleAsync());
    }

    [Fact]
    public async Task SupplierContractTotals_UseExpensesAndPaidState_NotContractAmount()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var created = await CreateContractManager(database)
            .CreateAsync(ValidContract(seeded, unitSpecific: false));
        var rows = await database.Context.Expenses
            .Where(expense => expense.SupplierContractId == created.ContractId)
            .OrderBy(expense => expense.Id)
            .ToListAsync();
        rows[0].Amount = 400m;
        rows[0].IsDone = true;
        rows[1].Amount = 250m;
        rows[2].Amount = 0m;
        await database.Context.SaveChangesAsync();
        await AddPaymentPostingAsync(database, rows[0]);
        database.Context.ChangeTracker.Clear();

        var contract = await new SupplierContractQueryService(database.Context)
            .GetDetailsAsync(created.ContractId!.Value);
        var supplier = await new SupplierQueryService(database.Context)
            .GetDetailsAsync(seeded.SupplierId);

        Assert.NotNull(contract);
        Assert.Equal(650m, contract.TotalExpenses);
        Assert.Equal(400m, contract.TotalPaid);
        Assert.Equal(250m, contract.Outstanding);
        Assert.NotEqual(contract.ContractAmount, contract.TotalPaid);
        Assert.NotNull(supplier);
        Assert.Equal(650m, supplier.TotalExpenses);
        Assert.Equal(400m, supplier.TotalPaid);
        Assert.Equal(250m, supplier.OutstandingAmount);
    }

    [Fact]
    public async Task PayAndReverseExpense_UpdatesSupplierAndContractSummariesWithoutChangingExpenseTotal()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var owner = TestDataBuilder.Owner(null!, "Supplier Expense Owner");
        owner.ApplicationUserId = null;
        database.Context.Owners.Add(owner);
        await database.Context.SaveChangesAsync();
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Supplier Expense Account",
            AccountValue = 5_000m
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();
        var project = await database.Context.Projects.FindAsync(seeded.ProjectId);
        project!.BankAccountsId = account.Id;
        await database.Context.SaveChangesAsync();
        var created = await CreateContractManager(database)
            .CreateAsync(ValidContract(seeded, unitSpecific: true));
        var schedule = await database.Context.Expenses
            .Where(expense => expense.SupplierContractId == created.ContractId)
            .OrderBy(expense => expense.Id)
            .ToListAsync();
        schedule[0].Amount = 300m;
        schedule[1].Amount = 200m;
        schedule[2].Amount = 0m;
        await database.Context.SaveChangesAsync();
        var operations = new ExpenseOperationsService(
            database.UnitOfWork,
            new FakeFileStorageService(),
            NullLogger<ExpenseOperationsService>.Instance);
        var supplierQueries = new SupplierQueryService(database.Context);
        var contractQueries = new SupplierContractQueryService(database.Context);

        var before = await supplierQueries.GetDetailsAsync(seeded.SupplierId);
        var clear = operations.Clear(new ClearExpenseOperationViewModel
        {
            Id = schedule[0].Id,
            Version = schedule[0].Version,
            BankAccountId = account.Id
        });
        var paidSupplier = await supplierQueries.GetDetailsAsync(seeded.SupplierId);
        var paidContract = await contractQueries.GetDetailsAsync(created.ContractId!.Value);
        var paidVersion = (await database.Context.Expenses.FindAsync(schedule[0].Id))!.Version;
        var reverse = operations.Unclear(new UnclearExpenseOperationViewModel
        {
            Id = schedule[0].Id,
            Version = paidVersion
        });
        var reversedSupplier = await supplierQueries.GetDetailsAsync(seeded.SupplierId);
        var reversedContract = await contractQueries.GetDetailsAsync(created.ContractId.Value);

        Assert.NotNull(before);
        Assert.Equal(500m, before.TotalExpenses);
        Assert.Equal(0m, before.TotalPaid);
        Assert.Equal(500m, before.OutstandingAmount);
        Assert.True(clear.Succeeded);
        Assert.NotNull(paidSupplier);
        Assert.Equal(500m, paidSupplier.TotalExpenses);
        Assert.Equal(300m, paidSupplier.TotalPaid);
        Assert.Equal(200m, paidSupplier.OutstandingAmount);
        Assert.Equal(12_000m, paidSupplier.TotalAgreementValue);
        Assert.NotEqual(paidSupplier.TotalAgreementValue, paidSupplier.TotalExpenses);
        Assert.NotNull(paidContract);
        Assert.Equal(3, paidContract.ExpenseCount);
        Assert.Equal(1, paidContract.PaidExpenseCount);
        Assert.Equal(2, paidContract.PendingExpenseCount);
        Assert.Equal(300m, paidContract.TotalPaid);
        Assert.Equal(200m, paidContract.Outstanding);
        Assert.Equal("Supplier Expense Account", paidContract.Expenses.Single(row => row.Id == schedule[0].Id).BankAccountName);
        Assert.True(reverse.Succeeded);
        Assert.NotNull(reversedSupplier);
        Assert.Equal(500m, reversedSupplier.TotalExpenses);
        Assert.Equal(0m, reversedSupplier.TotalPaid);
        Assert.Equal(200m, reversedSupplier.OutstandingAmount);
        Assert.NotNull(reversedContract);
        Assert.Equal(0m, reversedContract.TotalPaid);
        Assert.Equal(200m, reversedContract.Outstanding);
        Assert.Equal(2, reversedContract.PendingExpenseCount);
        Assert.Equal(1, reversedContract.ReversedExpenseCount);
    }

    [Fact]
    public async Task ExpenseSummaries_ClassifyPaidPendingReversedAndRequiresReviewAuthoritatively()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var model = ValidContract(seeded, unitSpecific: false);
        model.NumberOfPayments = 4;
        model.Payments = Enumerable.Range(0, 4).Select(i => new SupplierContractPaymentInput { Amount = 3000m, DueDate = new DateTime(2026, 1, 1).AddMonths(i) }).ToList();
        var created = await CreateContractManager(database).CreateAsync(model);
        var rows = await database.Context.Expenses
            .Where(expense => expense.SupplierContractId == created.ContractId)
            .OrderBy(expense => expense.Id)
            .ToListAsync();
        rows[0].Amount = 100m;
        rows[1].Amount = 200m;
        rows[2].Amount = 300m;
        rows[2].IsDone = true;
        rows[3].Amount = 400m;
        await database.Context.SaveChangesAsync();
        await AddPaymentPostingAsync(database, rows[0]);
        var reversedAccount = await AddPaymentPostingAsync(database, rows[1]);
        await AddReversalPostingAsync(database, reversedAccount, rows[1]);
        database.Context.ChangeTracker.Clear();

        var contractQueries = new SupplierContractQueryService(database.Context);
        var supplierQueries = new SupplierQueryService(database.Context);
        var contract = await contractQueries.GetDetailsAsync(created.ContractId!.Value);
        var contractIndex = Assert.Single((await contractQueries.GetIndexAsync(seeded.SupplierId)).Contracts);
        var supplier = await supplierQueries.GetDetailsAsync(seeded.SupplierId);
        var supplierIndex = Assert.Single((await supplierQueries.GetIndexAsync(null, null)).Suppliers);

        Assert.NotNull(contract);
        Assert.Equal(1_000m, contract.TotalExpenses);
        Assert.Equal(100m, contract.TotalPaid);
        Assert.Equal(400m, contract.Outstanding);
        Assert.Equal(1, contract.PaidExpenseCount);
        Assert.Equal(1, contract.PendingExpenseCount);
        Assert.Equal(1, contract.ReversedExpenseCount);
        Assert.Equal(1, contract.RequiresReviewExpenseCount);
        Assert.Contains(contract.Expenses, expense => expense.StatusLabel == "Paid");
        Assert.Contains(contract.Expenses, expense => expense.StatusLabel == "Pending");
        Assert.Contains(contract.Expenses, expense => expense.StatusLabel == "Payment Reversed");
        Assert.Contains(contract.Expenses, expense => expense.StatusLabel == "Requires Review");
        Assert.Equal(100m, contractIndex.Paid);
        Assert.Equal(400m, contractIndex.Outstanding);

        Assert.NotNull(supplier);
        Assert.Equal(100m, supplier.TotalPaid);
        Assert.Equal(400m, supplier.OutstandingAmount);
        Assert.Contains(supplier.Expenses, expense => expense.StatusLabel == "Paid");
        Assert.Contains(supplier.Expenses, expense => expense.StatusLabel == "Pending");
        Assert.Contains(supplier.Expenses, expense => expense.StatusLabel == "Payment Reversed");
        Assert.Contains(supplier.Expenses, expense => expense.StatusLabel == "Requires Review");
        Assert.Contains(supplier.Activity, activity =>
            activity.Title == "Expense recorded" && activity.Description.Contains("AED 100.00"));
        Assert.Equal(100m, supplierIndex.TotalPaid);
        Assert.Equal(400m, supplierIndex.Outstanding);
    }

    [Fact]
    public async Task ConnectedWorkspace_RendersSupplierContractAndExpenseNavigation()
    {
        using var factory = new CustomWebApplicationFactory();
        var ids = (SupplierId: 0, ContractId: 0, ExpenseId: 0, ProjectId: 0, UnitId: 0);
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var supplier = TestDataBuilder.Supplier();
            supplier.Name = "Connected Supplier";
            var service = TestDataBuilder.ServiceType();
            service.Name = "Connected Service";
            var unrelatedService = TestDataBuilder.Audit(new TypeOfService { Name = "Unrelated Contract Service" });
            var project = TestDataBuilder.Project("Connected Property");
            context.AddRange(supplier, service, unrelatedService, project);
            await context.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id, "CONNECTED-1");
            context.Units.Add(unit);
            await context.SaveChangesAsync();
            context.SupplierServices.Add(TestDataBuilder.Audit(new SupplierServices
            {
                SupplierId = supplier.Id,
                TypeOfServiceId = service.Id
            }));
            var contract = TestDataBuilder.Audit(new SupplierContract
            {
                SupplierId = supplier.Id,
                TypeOfServiceId = service.Id,
                ProjectId = project.Id,
                UnitId = unit.Id,
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 12, 31),
                Amount = 50_000m,
                NOOfPayment = 1,
                CopyAtt = string.Empty
            });
            context.SupplierContracts.Add(contract);
            await context.SaveChangesAsync();
            var expense = SupplierExpense(contract.Id, 0m, false);
            var pricedExpense = SupplierExpense(contract.Id, 1_250m, false);
            context.Expenses.AddRange(expense, pricedExpense);
            await context.SaveChangesAsync();
            ids = (supplier.Id, contract.Id, expense.Id, project.Id, unit.Id);
        });
        using var client = factory.CreateAuthenticatedClient("connected-workspace", ApplicationRoles.Employee);

        var supplierHtml = await client.GetStringAsync($"/Supplier/Details/{ids.SupplierId}");
        var createHtml = await client.GetStringAsync($"/SupplierContract/Create?supplierId={ids.SupplierId}");
        var contractHtml = await client.GetStringAsync($"/SupplierContract/Details/{ids.ContractId}");
        var expenseHtml = await client.GetStringAsync($"/Expenses/Details/{ids.ExpenseId}");
        var payHtml = await client.GetStringAsync($"/Expenses/{ids.ExpenseId}/Pay");
        var unitHistoryHtml = await client.GetStringAsync($"/Report/Unit/{ids.UnitId}");

        Assert.Contains($"/SupplierContract/Create?supplierId={ids.SupplierId}", supplierHtml);
        Assert.Contains("+ Create Contract", supplierHtml);
        Assert.Contains("Supplier selected from the supplier profile.", createHtml);
        Assert.Contains("Connected Service", createHtml);
        Assert.DoesNotContain("Unrelated Contract Service", createHtml);
        Assert.Contains($"/SupplierContract/Details/{ids.ContractId}", supplierHtml);
        Assert.Contains($"/SupplierContract/Details/{ids.ContractId}#contract-expenses", supplierHtml);
        Assert.Contains("Total Expense Amount", contractHtml);
        Assert.Contains("Expense Rows", contractHtml);
        Assert.Contains("Unit CONNECTED-1", contractHtml);
        Assert.Contains("id=\"contract-expenses\"", contractHtml);
        Assert.Contains("Back to Supplier", contractHtml);
        Assert.Contains("Amount not entered yet", contractHtml);
        Assert.Contains("AED 1,250.00", contractHtml);
        Assert.Contains("AED 1,250.00", supplierHtml);
        Assert.Contains("Enter Expense", contractHtml);
        Assert.Contains($"/Expenses/Details/{ids.ExpenseId}", contractHtml);
        Assert.Contains($"/Expenses/Edit/{ids.ExpenseId}", contractHtml);
        Assert.Contains($"/Expenses/{ids.ExpenseId}/Pay", contractHtml);
        Assert.Contains("Connected Supplier", expenseHtml);
        Assert.Contains($"SC-{ids.ContractId}", expenseHtml);
        Assert.Contains($"/Supplier/Details/{ids.SupplierId}", expenseHtml);
        Assert.Contains($"/SupplierContract/Details/{ids.ContractId}#contract-expenses", expenseHtml);
        Assert.Contains($"/Unit/Get/{ids.UnitId}", expenseHtml);
        Assert.Contains($"/Report/Unit/{ids.UnitId}", expenseHtml);
        Assert.Contains($"/Project/Get/{ids.ProjectId}", expenseHtml);
        Assert.Contains($"/Supplier/Details/{ids.SupplierId}", payHtml);
        Assert.Contains($"/SupplierContract/Details/{ids.ContractId}#contract-expenses", payHtml);
        Assert.Contains($"/Expenses/Details/{ids.ExpenseId}", unitHistoryHtml);
        Assert.Contains($"/Supplier/Details/{ids.SupplierId}", unitHistoryHtml);
        Assert.Contains($"/SupplierContract/Details/{ids.ContractId}", unitHistoryHtml);
    }

    [Fact]
    public void DashboardNavigation_ExposesSupplierContractsToStaffButNotOwners()
    {
        Assert.Contains(
            DashboardNavigation.Create("SupplierContract"),
            item => item.Controller == "SupplierContract" && item.IsActive == true);
        Assert.DoesNotContain(
            DashboardNavigation.CreateOwnerShell("Owner").Navigation,
            item => item.Controller is "Supplier" or "SupplierContract" or "Expenses");
    }

    [Fact]
    public async Task RemovingSupplierService_DoesNotDestroyHistoricalContract()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var replacement = TestDataBuilder.Audit(new TypeOfService { Name = "Replacement Service" });
        database.Context.TypeOfServices.Add(replacement);
        var contract = TestDataBuilder.Audit(new SupplierContract
        {
            SupplierId = seeded.SupplierId,
            TypeOfServiceId = seeded.ServiceId,
            ProjectId = seeded.ProjectId,
            StartDate = new DateTime(2025, 1, 1),
            EndDate = new DateTime(2025, 12, 31),
            Amount = 1_500m,
            NOOfPayment = 1,
            CopyAtt = string.Empty
        });
        database.Context.SupplierContracts.Add(contract);
        await database.Context.SaveChangesAsync();
        var supplier = await database.Context.Suppliers.AsNoTracking()
            .SingleAsync(item => item.Id == seeded.SupplierId);
        var manager = new SupplierManagerServices(
            database.UnitOfWork,
            new SupplierQueryService(database.Context),
            NullLogger<SupplierManagerServices>.Instance);

        var result = await manager.EditAsync(new EditSupplierViewModel
        {
            Id = supplier.Id,
            Name = supplier.Name,
            PhoneNumber = supplier.PhoneNumber,
            PhoneNumber2 = supplier.PhoneNumber2,
            Email = supplier.Email,
            Address = supplier.Address,
            BankName = supplier.BankName,
            AccNO = supplier.AccNO,
            SelectedServiceTypeIds = [replacement.Id]
        });

        database.Context.ChangeTracker.Clear();
        Assert.True(result.Succeeded);
        var historical = await database.Context.SupplierContracts
            .SingleAsync(item => item.Id == contract.Id);
        Assert.False(historical.IsDeleted);
        Assert.Equal(seeded.ServiceId, historical.TypeOfServiceId);
    }

    [Fact]
    public async Task UnitReport_AttributesUnitContractExpense_AndDoesNotAllocatePropertyExpense()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var unitContract = TestDataBuilder.Audit(new SupplierContract
        {
            SupplierId = seeded.SupplierId,
            TypeOfServiceId = seeded.ServiceId,
            ProjectId = seeded.ProjectId,
            UnitId = seeded.UnitId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            Amount = 2_000m,
            NOOfPayment = 1,
            CopyAtt = string.Empty
        });
        var propertyContract = TestDataBuilder.Audit(new SupplierContract
        {
            SupplierId = seeded.SupplierId,
            TypeOfServiceId = seeded.ServiceId,
            ProjectId = seeded.ProjectId,
            UnitId = null,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            Amount = 9_000m,
            NOOfPayment = 1,
            CopyAtt = string.Empty
        });
        database.Context.AddRange(unitContract, propertyContract);
        await database.Context.SaveChangesAsync();
        var owner = TestDataBuilder.Owner(null!, "Report Expense Owner");
        owner.ApplicationUserId = null;
        database.Context.Owners.Add(owner);
        await database.Context.SaveChangesAsync();
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Report Expense Account",
            AccountValue = 5_000m
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();
        (await database.Context.Projects.FindAsync(seeded.ProjectId))!.BankAccountsId = account.Id;
        var paidUnitExpense = SupplierExpense(unitContract.Id, 125m, false);
        var pendingUnitExpense = SupplierExpense(unitContract.Id, 75m, false);
        var paidPropertyExpense = SupplierExpense(propertyContract.Id, 900m, false);
        database.Context.Expenses.AddRange(paidUnitExpense, pendingUnitExpense, paidPropertyExpense);
        await database.Context.SaveChangesAsync();
        var operations = new ExpenseOperationsService(
            database.UnitOfWork,
            new FakeFileStorageService(),
            NullLogger<ExpenseOperationsService>.Instance);
        Assert.True(operations.Clear(new ClearExpenseOperationViewModel
        {
            Id = paidUnitExpense.Id,
            Version = paidUnitExpense.Version,
            BankAccountId = account.Id
        }).Succeeded);
        Assert.True(operations.Clear(new ClearExpenseOperationViewModel
        {
            Id = paidPropertyExpense.Id,
            Version = paidPropertyExpense.Version,
            BankAccountId = account.Id
        }).Succeeded);
        database.Context.ChangeTracker.Clear();

        var reportService = new MainReportService(
            database.UnitOfWork,
            new PaymentFinancialCollectionEvaluator(database.Context));
        var history = await reportService.BuildUnitFinancialHistoryAsync(
            new UnitFinancialHistoryFilterViewModel
            {
                UnitId = seeded.UnitId,
                FromDate = new DateTime(2026, 1, 1),
                ToDate = new DateTime(2026, 12, 31)
            });
        var report = await reportService.BuildPageAsync(
            new MainReportFilterViewModel
            {
                ProjectId = seeded.ProjectId,
                FromDate = new DateTime(2026, 1, 1),
                ToDate = new DateTime(2026, 12, 31)
            },
            includeReport: true);

        Assert.Equal(2, history.Expenses.Count);
        var historyRow = Assert.Single(history.Expenses, expense => expense.Status == "Paid");
        Assert.Equal(125m, historyRow.Amount);
        Assert.Equal("Maintenance", historyRow.ExpenseType);
        Assert.Equal("SC-" + unitContract.Id, historyRow.SourceReference);
        Assert.Equal("Supplier Contract", historyRow.SourceType);
        Assert.Equal(seeded.SupplierId, historyRow.SupplierId);
        Assert.Contains(history.Expenses, expense => expense.Status == "Pending" && expense.Amount == 75m);
        Assert.Equal(125m, history.Summary.Expenses);
        Assert.Equal(75m, history.Summary.PendingExpenses);
        Assert.Equal(-125m, history.Summary.NetIncome);
        var unitRow = Assert.Single(report.Rows, row => row.UnitId == seeded.UnitId);
        Assert.Equal(125m, unitRow.UnitExpenses);
        Assert.Equal(-125m, unitRow.NetIncome);
        Assert.DoesNotContain(report.Rows, row => row.UnitExpenses == 900m);
        Assert.NotEqual(unitContract.Amount, unitRow.UnitExpenses);
    }

    [Theory]
    [InlineData("Property", false)]
    [InlineData("Unit", false)]
    [InlineData("Service", false)]
    [InlineData("Property", true)]
    public async Task EditContract_ProtectedExpenseBlocksAttributionChangeWithoutPartialOrFinancialMutation(
        string changedAttribution,
        bool reversePayment)
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedAttributionScenarioAsync(database, postPayment: true, reversePayment);
        var beforeContract = await database.Context.SupplierContracts.AsNoTracking()
            .SingleAsync(contract => contract.Id == seeded.ContractId);
        var beforeBalance = (await database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(account => account.Id == seeded.AccountId)).AccountValue;
        var beforePostings = await GetExpensePostingSnapshotAsync(database, seeded.ExpenseId);
        var model = EditModel(beforeContract);
        model.StartDate = beforeContract.StartDate.AddDays(10);
        model.EndDate = beforeContract.EndDate.AddDays(10);
        model.Amount = beforeContract.Amount + 500m;
        switch (changedAttribution)
        {
            case "Property":
                model.ProjectId = seeded.OtherProjectId;
                model.UnitId = seeded.OtherProjectUnitId;
                break;
            case "Unit":
                model.UnitId = seeded.OtherUnitId;
                break;
            case "Service":
                model.TypeOfServiceId = seeded.OtherServiceId;
                break;
        }

        var result = await CreateContractManager(database).EditAsync(model);

        Assert.False(result.Succeeded);
        Assert.Contains("financial posting history", result.Error!, StringComparison.OrdinalIgnoreCase);
        database.Context.ChangeTracker.Clear();
        var afterContract = await database.Context.SupplierContracts.AsNoTracking()
            .SingleAsync(contract => contract.Id == seeded.ContractId);
        Assert.Equal(beforeContract.ProjectId, afterContract.ProjectId);
        Assert.Equal(beforeContract.UnitId, afterContract.UnitId);
        Assert.Equal(beforeContract.SupplierId, afterContract.SupplierId);
        Assert.Equal(beforeContract.TypeOfServiceId, afterContract.TypeOfServiceId);
        Assert.Equal(beforeContract.StartDate, afterContract.StartDate);
        Assert.Equal(beforeContract.EndDate, afterContract.EndDate);
        Assert.Equal(beforeContract.Amount, afterContract.Amount);
        Assert.Equal(beforeBalance, (await database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(account => account.Id == seeded.AccountId)).AccountValue);
        Assert.Equal(beforePostings, await GetExpensePostingSnapshotAsync(database, seeded.ExpenseId));
    }

    [Fact]
    public async Task EditContract_UnpostedPendingExpensesMayFollowValidAttributionChange()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedAttributionScenarioAsync(database, postPayment: false, reversePayment: false);
        var contract = await database.Context.SupplierContracts.AsNoTracking()
            .SingleAsync(item => item.Id == seeded.ContractId);
        var model = EditModel(contract);
        model.ProjectId = seeded.OtherProjectId;
        model.UnitId = seeded.OtherProjectUnitId;

        var result = await CreateContractManager(database).EditAsync(model);

        Assert.True(result.Succeeded);
        database.Context.ChangeTracker.Clear();
        var updated = await database.Context.SupplierContracts.AsNoTracking()
            .SingleAsync(item => item.Id == seeded.ContractId);
        Assert.Equal(seeded.OtherProjectId, updated.ProjectId);
        Assert.Equal(seeded.OtherProjectUnitId, updated.UnitId);
        Assert.Equal(3, await database.Context.Expenses.CountAsync(expense =>
            expense.SupplierContractId == seeded.ContractId && !expense.IsDeleted));
        Assert.Empty(await database.Context.BankAccountTransactions
            .Where(posting => posting.ExpenseId == seeded.ExpenseId)
            .ToListAsync());
    }

    [Fact]
    public async Task EditContract_ProtectedExpenseStillAllowsSafeAgreementChanges()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedAttributionScenarioAsync(database, postPayment: true, reversePayment: false);
        var contract = await database.Context.SupplierContracts.AsNoTracking()
            .SingleAsync(item => item.Id == seeded.ContractId);
        var model = EditModel(contract);
        model.StartDate = contract.StartDate.AddDays(1);
        model.EndDate = contract.EndDate.AddDays(2);
        model.Amount = 12_750m;
        model.NumberOfPayments = 4;
        var beforeBalance = (await database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(account => account.Id == seeded.AccountId)).AccountValue;
        var beforePostings = await GetExpensePostingSnapshotAsync(database, seeded.ExpenseId);

        var result = await CreateContractManager(database).EditAsync(model);

        Assert.True(result.Succeeded);
        database.Context.ChangeTracker.Clear();
        var updated = await database.Context.SupplierContracts.AsNoTracking()
            .SingleAsync(item => item.Id == seeded.ContractId);
        Assert.Equal(contract.ProjectId, updated.ProjectId);
        Assert.Equal(contract.UnitId, updated.UnitId);
        Assert.Equal(contract.SupplierId, updated.SupplierId);
        Assert.Equal(contract.TypeOfServiceId, updated.TypeOfServiceId);
        Assert.Equal(model.StartDate, updated.StartDate);
        Assert.Equal(model.EndDate, updated.EndDate);
        Assert.Equal(model.Amount, updated.Amount);
        Assert.Equal(model.NumberOfPayments, updated.NOOfPayment);
        Assert.Equal(beforeBalance, (await database.Context.BankAccounts.AsNoTracking()
            .SingleAsync(account => account.Id == seeded.AccountId)).AccountValue);
        Assert.Equal(beforePostings, await GetExpensePostingSnapshotAsync(database, seeded.ExpenseId));
    }

    [Fact]
    public async Task EditContract_ProtectedAttributionErrorIsSurfacedThroughModelState()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedAttributionScenarioAsync(database, postPayment: true, reversePayment: false);
        var contract = await database.Context.SupplierContracts.AsNoTracking()
            .SingleAsync(item => item.Id == seeded.ContractId);
        var model = EditModel(contract);
        model.UnitId = seeded.OtherUnitId;
        var controller = new SupplierContractController(
            CreateContractManager(database),
            new FakeFileStorageService());

        var action = await controller.Edit(seeded.ContractId, model, CancellationToken.None);

        var view = Assert.IsType<ViewResult>(action);
        Assert.Contains(view.ViewData.ModelState[string.Empty]!.Errors,
            error => error.ErrorMessage.Contains("financial posting history", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(ApplicationRoles.Admin, HttpStatusCode.OK)]
    [InlineData(ApplicationRoles.Employee, HttpStatusCode.OK)]
    [InlineData(ApplicationRoles.Owner, HttpStatusCode.Forbidden)]
    public async Task SupplierContractCreate_EnforcesStaffAuthorization(string role, HttpStatusCode expected)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient($"{role}-supplier-contract", role);

        var response = await client.GetAsync("/SupplierContract/Create");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task SupplierContractCreate_AnonymousDenied_AndPostWithoutAntiforgeryRejected()
    {
        using var factory = new CustomWebApplicationFactory();
        using var anonymous = factory.CreateUnauthenticatedClient();
        using var employee = factory.CreateAuthenticatedClient("employee-supplier-contract", ApplicationRoles.Employee);

        var anonymousResponse = await anonymous.GetAsync("/SupplierContract/Create");
        var postResponse = await employee.PostAsync(
            "/SupplierContract/Create",
            new FormUrlEncodedContent(new Dictionary<string, string>()));

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, postResponse.StatusCode);
    }

    [Fact]
    public async Task MultipleServices_CreateReadFilterAndEdit_PreserveOneContractSchedule()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var second = TestDataBuilder.Audit(new TypeOfService { Name = "Electrical" });
        database.Context.Add(second);
        await database.Context.SaveChangesAsync();
        database.Context.Add(TestDataBuilder.Audit(new SupplierServices
        {
            SupplierId = seeded.SupplierId, TypeOfServiceId = second.Id
        }));
        await database.Context.SaveChangesAsync();
        var model = ValidContract(seeded, false);
        model.TypeOfServiceId = null;
        model.TypeOfServiceIds = [seeded.ServiceId, second.Id, second.Id];
        var manager = CreateContractManager(database);
        var result = await manager.CreateAsync(model);
        Assert.True(result.Succeeded, result.Error);
        database.Context.ChangeTracker.Clear();
        var contract = await database.Context.SupplierContracts.Include(item => item.Services)
            .SingleAsync(item => item.Id == result.ContractId);
        Assert.Equal(2, contract.Services.Count);
        var expenses = await database.Context.Expenses.Where(item => item.SupplierContractId == contract.Id).ToListAsync();
        Assert.Equal(3, expenses.Count);
        Assert.Equal(model.Amount, contract.Amount);
        var details = await manager.GetDetailsAsync(contract.Id);
        Assert.Contains(second.Name, details!.ServiceName);
        var index = await manager.GetIndexAsync(seeded.SupplierId);
        Assert.Contains(second.Name, Assert.Single(index.Contracts).ServiceName);
        var filtered = await new ExpenseQueryService(database.Context).GetIndexAsync(new ExpenseIndexQuery { ServiceId = second.Id });
        Assert.Equal(3, filtered.Expenses.Count);
        Assert.All(filtered.Expenses, expense => Assert.Contains(second.Name, expense.ServiceName));
        var supplierDetails = await new SupplierQueryService(database.Context).GetDetailsAsync(seeded.SupplierId);
        Assert.Contains(second.Name, Assert.Single(supplierDetails!.Contracts).ServiceName);
        var edit = (await manager.GetEditAsync(contract.Id))!;
        Assert.Equal(2, edit.TypeOfServiceIds.Count);
        edit.TypeOfServiceIds = [second.Id];
        var edited = await manager.EditAsync(edit);
        Assert.True(edited.Succeeded, edited.Error);
        database.Context.ChangeTracker.Clear();
        Assert.Equal(second.Id, Assert.Single((await database.Context.SupplierContracts
            .Include(item => item.Services).SingleAsync(item => item.Id == contract.Id)).Services).TypeOfServiceId);
    }

    [Fact]
    public async Task MultipleServices_AddingServiceAfterPaymentIsRejected()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedAttributionScenarioAsync(database, postPayment: true, reversePayment: false);
        var manager = CreateContractManager(database);
        var edit = (await manager.GetEditAsync(seeded.ContractId))!;
        var originalIds = edit.TypeOfServiceIds.ToArray();
        edit.TypeOfServiceIds.Add(seeded.OtherServiceId);
        var result = await manager.EditAsync(edit);
        Assert.False(result.Succeeded);
        Assert.Contains("financial posting history", result.Error!);
        database.Context.ChangeTracker.Clear();
        Assert.Equal(originalIds, (await manager.GetEditAsync(seeded.ContractId))!.TypeOfServiceIds);
    }

    [Fact]
    public async Task MultipleServices_RejectsAnyServiceNotOfferedBySupplier()
    {
        await using var database = await CreateDatabaseAsync();
        var seeded = await SeedContractOptionsAsync(database);
        var model = ValidContract(seeded, false);
        model.TypeOfServiceIds = [seeded.ServiceId, int.MaxValue];
        var result = await CreateContractManager(database).CreateAsync(model);
        Assert.False(result.Succeeded);
        Assert.Empty(await database.Context.SupplierContracts.ToListAsync());
        Assert.Empty(await database.Context.Expenses.ToListAsync());
    }

    private static SupplierContractManagerService CreateContractManager(
        SqliteTestDatabase database,
        IExpenseScheduleService? schedule = null) => new(
        database.UnitOfWork,
        new SupplierContractQueryService(database.Context),
        schedule ?? new ExpenseScheduleService(
            database.UnitOfWork,
            NullLogger<ExpenseScheduleService>.Instance),
        new FakeFileStorageService(),
        NullLogger<SupplierContractManagerService>.Instance);

    private static async Task<SqliteTestDatabase> CreateDatabaseAsync()
    {
        var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        return database;
    }

    private static async Task<BankAccounts> AddPaymentPostingAsync(
        SqliteTestDatabase database,
        HossamFullAuth.Models.Entities.Expenses expense)
    {
        var owner = TestDataBuilder.Owner(null!, $"Contract Expense Owner {expense.Id}");
        owner.ApplicationUserId = null;
        database.Context.Owners.Add(owner);
        await database.Context.SaveChangesAsync();
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = $"Contract Expense Account {expense.Id}",
            AccountValue = 2_000m
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();
        var balanceBefore = account.AccountValue;
        account.AccountValue -= expense.Amount;
        expense.IsDone = true;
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
        return account;
    }

    private static async Task AddReversalPostingAsync(
        SqliteTestDatabase database,
        BankAccounts account,
        HossamFullAuth.Models.Entities.Expenses expense)
    {
        var balanceBefore = account.AccountValue;
        account.AccountValue += expense.Amount;
        expense.IsDone = false;
        expense.BankAccountsId = null;
        database.Context.BankAccountTransactions.Add(TestDataBuilder.Audit(new BankAccountTransaction
        {
            BankAccountId = account.Id,
            ExpenseId = expense.Id,
            TransactionType = BankAccountTransactionType.ExpenseReversal,
            Direction = BankAccountTransactionDirection.Credit,
            Amount = expense.Amount,
            BalanceBefore = balanceBefore,
            BalanceAfter = account.AccountValue,
            TransactionDate = expense.Date,
            Description = $"Expense #{expense.Id} reversal"
        }));
        await database.Context.SaveChangesAsync();
    }

    private static async Task<ContractOptionIds> SeedContractOptionsAsync(SqliteTestDatabase database)
    {
        var supplier = TestDataBuilder.Supplier();
        var service = TestDataBuilder.ServiceType();
        var project = TestDataBuilder.Project("Supplier Contract Property");
        database.Context.AddRange(supplier, service, project);
        await database.Context.SaveChangesAsync();
        var unit = TestDataBuilder.Unit(project.Id, "SC-U1");
        var link = TestDataBuilder.Audit(new SupplierServices
        {
            SupplierId = supplier.Id,
            TypeOfServiceId = service.Id
        });
        database.Context.AddRange(unit, link);
        await database.Context.SaveChangesAsync();
        return new ContractOptionIds(supplier.Id, service.Id, project.Id, unit.Id);
    }

    private static CreateSupplierContractPageViewModel ValidContract(
        ContractOptionIds seeded,
        bool unitSpecific) => new()
    {
        SupplierId = seeded.SupplierId,
        TypeOfServiceId = seeded.ServiceId,
        ProjectId = seeded.ProjectId,
        IsUnitSpecific = unitSpecific,
        UnitId = unitSpecific ? seeded.UnitId : null,
        StartDate = new DateTime(2026, 1, 1),
        EndDate = new DateTime(2026, 12, 31),
        Amount = 12_000m,
        NumberOfPayments = 3,
        Payments = Enumerable.Range(0, 3).Select(i => new SupplierContractPaymentInput {
            Amount = 4000m, DueDate = new DateTime(2026, 1, 1).AddMonths(i),
            BankName = $"Bank {i}", BankAccountNumber = $"000{i}", ChequeNumber = $"CHQ-{i}"
        }).ToList()
    };

    private static EditSupplierContractPageViewModel EditModel(SupplierContract contract) => new()
    {
        Id = contract.Id,
        SupplierId = contract.SupplierId,
        TypeOfServiceId = contract.TypeOfServiceId,
        ProjectId = contract.ProjectId,
        IsUnitSpecific = contract.UnitId.HasValue,
        UnitId = contract.UnitId,
        StartDate = contract.StartDate,
        EndDate = contract.EndDate,
        Amount = contract.Amount,
        NumberOfPayments = contract.NOOfPayment,
        ExistingAttachmentKey = contract.CopyAtt,
        IsClosed = contract.IsClosed
    };

    private static async Task<AttributionScenario> SeedAttributionScenarioAsync(
        SqliteTestDatabase database,
        bool postPayment,
        bool reversePayment)
    {
        var seeded = await SeedContractOptionsAsync(database);
        var otherService = TestDataBuilder.Audit(new TypeOfService { Name = "Electrical" });
        var otherProject = TestDataBuilder.Project("Other Attribution Property");
        database.Context.AddRange(otherService, otherProject);
        await database.Context.SaveChangesAsync();
        var otherUnit = TestDataBuilder.Unit(seeded.ProjectId, "SC-U2");
        var otherProjectUnit = TestDataBuilder.Unit(otherProject.Id, "OTHER-U1");
        var serviceLink = TestDataBuilder.Audit(new SupplierServices
        {
            SupplierId = seeded.SupplierId,
            TypeOfServiceId = otherService.Id
        });
        var owner = TestDataBuilder.Owner(null!, "Attribution Owner");
        owner.ApplicationUserId = null;
        database.Context.AddRange(otherUnit, otherProjectUnit, serviceLink, owner);
        await database.Context.SaveChangesAsync();
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Attribution Account",
            AccountValue = 5_000m
        });
        database.Context.BankAccounts.Add(account);
        await database.Context.SaveChangesAsync();
        (await database.Context.Projects.FindAsync(seeded.ProjectId))!.BankAccountsId = account.Id;
        await database.Context.SaveChangesAsync();

        var created = await CreateContractManager(database)
            .CreateAsync(ValidContract(seeded, unitSpecific: true));
        var expense = await database.Context.Expenses
            .Where(item => item.SupplierContractId == created.ContractId)
            .OrderBy(item => item.Id)
            .FirstAsync();
        if (postPayment)
        {
            expense.Amount = 300m;
            await database.Context.SaveChangesAsync();
            var operations = new ExpenseOperationsService(
                database.UnitOfWork,
                new FakeFileStorageService(),
                NullLogger<ExpenseOperationsService>.Instance);
            var payment = operations.Clear(new ClearExpenseOperationViewModel
            {
                Id = expense.Id,
                Version = expense.Version,
                BankAccountId = account.Id
            });
            Assert.True(payment.Succeeded);
            if (reversePayment)
            {
                var reversal = operations.Unclear(new UnclearExpenseOperationViewModel
                {
                    Id = expense.Id,
                    Version = (await database.Context.Expenses.FindAsync(expense.Id))!.Version
                });
                Assert.True(reversal.Succeeded);
            }
        }

        return new AttributionScenario(
            created.ContractId!.Value,
            expense.Id,
            account.Id,
            otherService.Id,
            otherProject.Id,
            otherUnit.Id,
            otherProjectUnit.Id);
    }

    private static async Task<IReadOnlyList<ExpensePostingSnapshot>> GetExpensePostingSnapshotAsync(
        SqliteTestDatabase database,
        int expenseId) => await database.Context.BankAccountTransactions.AsNoTracking()
        .Where(posting => posting.ExpenseId == expenseId)
        .OrderBy(posting => posting.Id)
        .Select(posting => new ExpensePostingSnapshot(
            posting.Id,
            posting.TransactionType,
            posting.Direction,
            posting.Amount,
            posting.BalanceBefore,
            posting.BalanceAfter))
        .ToListAsync();

    private static HossamFullAuth.Models.Entities.Expenses SupplierExpense(int contractId, decimal amount, bool paid) =>
        TestDataBuilder.Audit(new HossamFullAuth.Models.Entities.Expenses
        {
            SupplierContractId = contractId,
            Amount = amount,
            Date = new DateTime(2026, 6, 1),
            IsDone = paid,
            ReceiptAtt = string.Empty,
            ApprovalAtt = string.Empty,
            Description = "Supplier contract expense"
        });

    private sealed record ContractOptionIds(int SupplierId, int ServiceId, int ProjectId, int UnitId);
    private sealed record AttributionScenario(
        int ContractId,
        int ExpenseId,
        int AccountId,
        int OtherServiceId,
        int OtherProjectId,
        int OtherUnitId,
        int OtherProjectUnitId);
    private sealed record ExpensePostingSnapshot(
        int Id,
        BankAccountTransactionType TransactionType,
        BankAccountTransactionDirection Direction,
        decimal Amount,
        decimal BalanceBefore,
        decimal BalanceAfter);

    private sealed class FailingExpenseSchedule : IExpenseScheduleService
    {
        public bool CreateForSupplierContract(int? supplierContractId) => false;
        public bool QueueForSupplierContract(int supplierContractId, IReadOnlyList<SupplierContractPaymentInput>? payments = null) => false;
        public ExpenseScheduleOperationResult SynchronizeSupplierContractSchedule(int supplierContractId, int numberOfPayments) =>
            ExpenseScheduleOperationResult.Failure(ExpenseScheduleStatus.NotFound, "Forced failure.");
        public bool CreateForRequest(int? requestId) => false;
        public bool QueueForRequest(int requestId) => false;
        public void CreateSubmittedRequestSchedule(CreateRequestViewModel request) => throw new NotSupportedException();
        public ExpenseScheduleOperationResult ChangePaymentCount(
            int? id,
            ExpenseSourceType sourceType,
            int numberOfPayments) =>
            ExpenseScheduleOperationResult.Failure(ExpenseScheduleStatus.NotFound, "Forced failure.");
    }
}
