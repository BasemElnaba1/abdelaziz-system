using System.Net;
using System.Text.RegularExpressions;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Tests.Integration.BankAccountModule;

public sealed partial class BankAccountWorkflowTests
{
    [Fact]
    public async Task Edit_ChangesNameButCannotOverwriteBalance()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAccountAsync(factory);
        using var client = factory.CreateAuthenticatedClient(
            TestDataBuilder.AuditUserId,
            ApplicationRoles.Employee);

        var editHtml = await client.GetStringAsync($"/BankAccount/Edit/{seeded.AccountId}");
        Assert.Contains("Current Balance", editHtml);
        Assert.DoesNotContain("name=\"AccountValue\"", editHtml);
        var token = ExtractAntiforgeryToken(editHtml);

        var response = await client.PostAsync("/BankAccount/Edit", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("Id", seeded.AccountId.ToString()),
            new("Version", seeded.Version.ToString()),
            new("AccountName", "Renamed Operating Account"),
            new("AccountValue", "1.00")
        ]));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/BankAccount/Get/{seeded.AccountId}", response.Headers.Location?.OriginalString);
        await factory.WithDbContextAsync(async context =>
        {
            var account = await context.BankAccounts.AsNoTracking()
                .SingleAsync(item => item.Id == seeded.AccountId);
            Assert.Equal("Renamed Operating Account", account.AccountName);
            Assert.Equal(4_250m, account.AccountValue);
        });
    }

    [Fact]
    public async Task Details_ShowsOnlyDirectRelatedActivityAndConnectedRecords()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAccountWithExpenseAsync(factory);
        using var client = factory.CreateAuthenticatedClient(
            TestDataBuilder.AuditUserId,
            ApplicationRoles.Admin);

        var html = await client.GetStringAsync($"/BankAccount/Get/{seeded.AccountId}");

        Assert.Contains("Current Balance", html);
        Assert.Contains("Related Outgoing Records", html);
        Assert.Contains("Annual service invoice", html);
        Assert.Contains("350.00", html);
        Assert.Contains("Paid", html);
        Assert.Contains("Connected Properties", html);
        Assert.Contains("Account Activity Property", html);
        Assert.Contains("This activity is contextual", html);
        Assert.Contains("Bank Account Transactions are the authoritative account-movement record", html);
        Assert.Contains("Deletion unavailable", html);
    }

    [Fact]
    public async Task Selector_FiltersDeletedAccountsAndEnforcesPropertyScope()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var allowed = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Allowed",
            AccountValue = 100,
        });
        var deleted = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Deleted",
            AccountValue = 100,
            IsDeleted = true
        });
        var unrelated = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Unrelated",
            AccountValue = 100,
        });
        var project = TestDataBuilder.Project("Scoped Property");
        project.BankAccounts = allowed;
        database.Context.AddRange(allowed, deleted, unrelated, project);
        await database.Context.SaveChangesAsync();

        var selector = new BankAccountSelectionService(database.Context);
        var options = await selector.GetForProjectAsync(project.Id);

        Assert.Collection(options, option => Assert.Equal(allowed.Id, option.Id));
        Assert.True(selector.IsActive(allowed.Id));
        Assert.False(selector.IsActive(deleted.Id));
        Assert.True(selector.IsAllowedForProject(allowed.Id, project.Id));
        Assert.False(selector.IsAllowedForProject(deleted.Id, project.Id));
        Assert.False(selector.IsAllowedForProject(unrelated.Id, project.Id));
    }

    [Fact]
    public async Task Selector_PropertyWithoutAssignedAccount_HasNoAccountScope()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "Active But Unrelated",
            AccountValue = 100,
        });
        var project = TestDataBuilder.Project("Property Without Account Scope");
        database.Context.AddRange(account, project);
        await database.Context.SaveChangesAsync();

        var selector = new BankAccountSelectionService(database.Context);
        var options = await selector.GetForProjectAsync(project.Id);

        Assert.Empty(options);
        Assert.False(selector.IsAllowedForProject(account.Id, project.Id));
    }

    [Fact]
    public async Task ReferencedAccount_CannotBeHardDeletedAndFinancialRecordRemains()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "History Owner");
        database.Context.Owners.Add(owner);
        await database.Context.SaveChangesAsync();
        var account = TestDataBuilder.Audit(new BankAccounts
        {
            AccountName = "History Account",
            AccountValue = 900,
        });
        var project = TestDataBuilder.Project("History Property");
        project.OwnerId = owner.Id;
        var supplier = TestDataBuilder.Supplier();
        var service = TestDataBuilder.ServiceType();
        database.Context.AddRange(account, project, supplier, service);
        await database.Context.SaveChangesAsync();
        var request = TestDataBuilder.Request(project.Id, null, supplier.Id, service.Id);
        database.Context.Requests.Add(request);
        await database.Context.SaveChangesAsync();
        var expense = TestDataBuilder.Expense(request.Id, 100, isDone: true);
        expense.BankAccountsId = account.Id;
        database.Context.Expenses.Add(expense);
        await database.Context.SaveChangesAsync();
        var expenseId = expense.Id;

        database.Context.ChangeTracker.Clear();
        var persistedAccount = await database.Context.BankAccounts.FindAsync(account.Id);
        database.Context.BankAccounts.Remove(persistedAccount!);
        await Assert.ThrowsAsync<DbUpdateException>(() => database.Context.SaveChangesAsync());
        database.Context.ChangeTracker.Clear();

        Assert.NotNull(await database.Context.BankAccounts.FindAsync(account.Id));
        Assert.NotNull(await database.Context.Expenses.FindAsync(expenseId));
    }

    private static async Task<SeededAccount> SeedAccountAsync(CustomWebApplicationFactory factory)
    {
        var result = new SeededAccount();
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Operating Account",
                AccountValue = 4_250m,
            });
            context.BankAccounts.Add(account);
            await context.SaveChangesAsync();
            result = new SeededAccount(account.Id, account.Version);
        });
        return result;
    }

    private static async Task<SeededAccount> SeedAccountWithExpenseAsync(CustomWebApplicationFactory factory)
    {
        var result = new SeededAccount();
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Activity Owner");
            context.Owners.Add(owner);
            await context.SaveChangesAsync();
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Activity Account",
                AccountValue = 3_650m,
            });
            var project = TestDataBuilder.Project("Account Activity Property");
            project.OwnerId = owner.Id;
            project.BankAccounts = account;
            var supplier = TestDataBuilder.Supplier();
            var service = TestDataBuilder.ServiceType();
            context.AddRange(account, project, supplier, service);
            await context.SaveChangesAsync();
            var request = TestDataBuilder.Request(project.Id, null, supplier.Id, service.Id);
            context.Requests.Add(request);
            await context.SaveChangesAsync();
            var expense = TestDataBuilder.Expense(request.Id, 350m, isDone: true);
            expense.BankAccountsId = account.Id;
            expense.Description = "Annual service invoice";
            context.Expenses.Add(expense);
            await context.SaveChangesAsync();
            result = new SeededAccount(account.Id, account.Version);
        });
        return result;
    }

    private static string ExtractAntiforgeryToken(string html)
    {
        var match = AntiforgeryTokenRegex().Match(html);
        Assert.True(match.Success, "No anti-forgery token was rendered.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex AntiforgeryTokenRegex();

    private sealed record SeededAccount(
        int AccountId = 0,
        Guid Version = default);
}
