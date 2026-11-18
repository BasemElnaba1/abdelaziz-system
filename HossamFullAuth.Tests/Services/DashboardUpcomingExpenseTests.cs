using System.Net;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.Expenses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Services;

public sealed class DashboardUpcomingExpenseTests
{
    [Fact]
    public async Task Upcoming_UsesDueDatesAndFullThirtyDayWindow_ExcludesPaidReversedDeletedAndUnscheduled()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var today = new DateTime(2026, 9, 27);
        var seed = await Seed(database.Context, today);
        var account = TestDataBuilder.Audit(new BankAccounts { AccountName = "Expense bank", AccountValue = 10000 });
        database.Context.Add(account); await database.Context.SaveChangesAsync();
        var project = await database.Context.Projects.FindAsync(seed.ProjectId);
        project!.BankAccountsId = account.Id; await database.Context.SaveChangesAsync();
        var operations = new ExpenseOperationsService(database.UnitOfWork, new FakeFileStorageService(), NullLogger<ExpenseOperationsService>.Instance);
        var reversed = await database.Context.Expenses.FindAsync(seed.ReversedId);
        Assert.True(operations.Clear(new() { Id = reversed!.Id, Version = reversed.Version, BankAccountId = account.Id }).Succeeded);
        Assert.True(operations.Unclear(new() { Id = reversed.Id, Version = reversed.Version }).Succeeded);
        var postingCount = await database.Context.BankAccountTransactions.CountAsync();
        database.Context.ChangeTracker.Clear();

        var rows = await database.UnitOfWork.ExpensesRepository.GetDashboardUpcomingAsync(today.AddHours(15));

        Assert.Equal(new[] { 0, 1, 2, 30 }, rows.Select(r => (r.DueDate.Date - today).Days));
        Assert.Equal(new[] { 10m, 20m, 40m, 30m }, rows.Select(r => r.Amount));
        Assert.Equal(100m, new DashboardUpcomingExpensesModel(today, rows).TotalAmount);
        Assert.Contains(rows, r => r.SourceReference == "UPCOMING-REQUEST");
        Assert.All(rows, r => Assert.Equal("Upcoming Property", r.PropertyName));
        Assert.Empty(database.Context.ChangeTracker.Entries());
        Assert.Equal(postingCount, await database.Context.BankAccountTransactions.CountAsync());
        Assert.Equal(10000m, await database.Context.BankAccounts.Select(a => a.AccountValue).SingleAsync());
    }

    [Theory]
    [InlineData(ApplicationRoles.Employee)]
    [InlineData(ApplicationRoles.Admin)]
    public async Task StaffDashboard_ShowsUpcomingTotalAndExpenseLinks(string role)
    {
        using var factory = new CustomWebApplicationFactory();
        await factory.WithDbContextAsync(async db =>
        {
            var seed = await Seed(db, DateTime.Today);
            // This row is reserved for the reversal test, not this dashboard example.
            (await db.Expenses.FindAsync(seed.ReversedId))!.IsDeleted = true;
            await db.SaveChangesAsync();
        });
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, role);
        var html = await client.GetStringAsync("/Dashboard");
        var section = System.Text.RegularExpressions.Regex.Match(html,
            "<section[^>]*aria-labelledby=\"upcoming-expenses-title\"[\\s\\S]*?</section>").Value;
        Assert.Contains("Expenses Due in the Next 30 Days", section);
        Assert.Contains("AED 100.00", section);
        Assert.Contains("4 expenses due", section);
        Assert.Contains("Due today", section);
        Assert.Contains("/Expenses/Details/", section);
        Assert.Contains("Upcoming Property", section);
        Assert.Contains("UPCOMING-REQUEST", section);
        Assert.DoesNotContain("Excluded", section);
        using var tenant = factory.CreateAuthenticatedClient("tenant-upcoming", ApplicationRoles.User);
        Assert.Equal(HttpStatusCode.Forbidden, (await tenant.GetAsync("/Dashboard")).StatusCode);
    }

    [Fact]
    public async Task Dashboard_ShowsEmptyUpcomingState()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient("empty-dashboard", ApplicationRoles.Employee);
        var html = await client.GetStringAsync("/Dashboard");
        Assert.Contains("No pending expenses are due in the next 30 days.", html);
    }

    private static async Task<(int ProjectId, int ReversedId)> Seed(AppDbContext db, DateTime today)
    {
        await TestDataBuilder.SeedAuditUserAsync(db);
        var project = TestDataBuilder.Project("Upcoming Property"); var supplier = TestDataBuilder.Supplier(); var type = TestDataBuilder.ServiceType();
        db.AddRange(project, supplier, type); await db.SaveChangesAsync();
        var contract = TestDataBuilder.Audit(new SupplierContract {
            SupplierId = supplier.Id, ProjectId = project.Id, StartDate = today.AddYears(-1), EndDate = today.AddYears(1), Amount = 5000, NOOfPayment = 1, CopyAtt = ""
        });
        db.Add(contract); await db.SaveChangesAsync();
        HossamFullAuth.Models.Entities.Expenses Make(decimal amount, DateTime? due, string description = "Upcoming installment") =>
            TestDataBuilder.Audit(new HossamFullAuth.Models.Entities.Expenses {
                SupplierContractId = contract.Id, Amount = amount, Date = today.AddYears(-2), DueDate = due,
                Description = description, ReceiptAtt = "", ApprovalAtt = "", BankName = "Scheduled bank", ChequeNumber = "00012"
            });
        var paid = Make(200, today.AddDays(3), "Excluded paid"); paid.IsDone = true;
        var deleted = Make(300, today.AddDays(4), "Excluded deleted"); deleted.IsDeleted = true;
        var reversed = Make(500, today.AddDays(5), "Excluded reversal");
        db.AddRange(Make(30, today.AddDays(30).AddHours(23)), Make(20, today.AddDays(1)), Make(10, today),
            Make(100, today.AddDays(-1), "Excluded overdue"), Make(100, today.AddDays(31), "Excluded future"),
            Make(100, null, "Excluded no due date"), paid, deleted, reversed);
        var request = TestDataBuilder.Request(project.Id, null, supplier.Id, type.Id);
        request.UniqueColm = "UPCOMING-REQUEST";
        db.Add(request); await db.SaveChangesAsync();
        var requestExpense = Make(40, today.AddDays(2)); requestExpense.SupplierContractId = null; requestExpense.RequestId = request.Id;
        db.Add(requestExpense); await db.SaveChangesAsync();
        return (project.Id, reversed.Id);
    }
}
