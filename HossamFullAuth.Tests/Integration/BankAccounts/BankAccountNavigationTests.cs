using System.Net;
using System.Text.RegularExpressions;
using System.Text.Json;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Security;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Dashboard;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Tests.Integration.BankAccountModule;

public sealed partial class BankAccountNavigationTests
{
    [Fact]
    public async Task Model_HasNoBankAccountOwnerPropertyOrForeignKey()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var entityType = database.Context.Model.FindEntityType(typeof(BankAccounts));

        Assert.NotNull(entityType);
        Assert.DoesNotContain(entityType!.GetProperties(), property => property.Name == "OwnerId");
        Assert.DoesNotContain(entityType.GetForeignKeys(), foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == typeof(Owner));
    }

    [Fact]
    public void DashboardNavigation_DoesNotExposeBankAccountsInEitherShell()
    {
        Assert.DoesNotContain(
            DashboardNavigation.Create("BankAccount"),
            item => item.Controller == "BankAccount");
        Assert.DoesNotContain(
            DashboardNavigation.CreateOwnerShell("Owner").Navigation,
            item => item.Controller == "BankAccount");
    }

    [Theory]
    [InlineData(null, null, HttpStatusCode.Unauthorized)]
    [InlineData(ApplicationRoles.Owner, TestDataBuilder.AuditUserId, HttpStatusCode.Forbidden)]
    [InlineData(ApplicationRoles.Admin, TestDataBuilder.AuditUserId, HttpStatusCode.OK)]
    [InlineData(ApplicationRoles.Employee, TestDataBuilder.AuditUserId, HttpStatusCode.OK)]
    public async Task IndexAndCreate_EnforceStaffAuthorization(
        string? role,
        string? userId,
        HttpStatusCode expected)
    {
        using var factory = new CustomWebApplicationFactory();
        var ownerId = await SeedOwnerAsync(factory);
        using var client = userId is null
            ? factory.CreateUnauthenticatedClient()
            : factory.CreateAuthenticatedClient(userId, role!);

        var index = await client.GetAsync("/BankAccount");
        var create = await client.GetAsync($"/BankAccount/Create/{ownerId}");

        Assert.Equal(expected, index.StatusCode);
        Assert.Equal(expected, create.StatusCode);
    }

    [Fact]
    public async Task StaffIndex_HidesOwnerManagementWhileDirectCreateRouteRemainsAvailable()
    {
        using var factory = new CustomWebApplicationFactory();
        await SeedOwnerAsync(factory);
        using var client = factory.CreateAuthenticatedClient(
            TestDataBuilder.AuditUserId,
            ApplicationRoles.Admin);

        var indexHtml = await client.GetStringAsync("/BankAccount");
        Assert.Contains("Bank Accounts", indexHtml);
        Assert.Contains("Manage from Properties", indexHtml);
        Assert.DoesNotContain("Select an owner", indexHtml);
        Assert.DoesNotContain(">Owner<", indexHtml);

        var token = await GetAntiforgeryTokenAsync(client, "/BankAccount/Create");
        var response = await client.PostAsync("/BankAccount/Create", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("AccountName", "Navigation Test Account"),
            new("AccountValue", "1250.50")
        ]));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/BankAccount", response.Headers.Location?.OriginalString);
        await factory.WithDbContextAsync(async context =>
        {
            var account = await context.BankAccounts.AsNoTracking()
                .SingleAsync(item => item.AccountName == "Navigation Test Account");
            Assert.Equal(1_250.50m, account.AccountValue);
        });
    }

    [Fact]
    public async Task PropertyDetails_CreateViewAndEdit_PreserveAndValidatePropertyScope()
    {
        using var factory = new CustomWebApplicationFactory();
        var ownerId = await SeedOwnerAsync(factory);
        var propertyId = 0;
        var otherPropertyId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            var property = TestDataBuilder.Project("Scoped Property");
            property.OwnerId = ownerId;
            var otherProperty = TestDataBuilder.Project("Other Property");
            otherProperty.OwnerId = ownerId;
            context.Projects.AddRange(property, otherProperty);
            await context.SaveChangesAsync();
            propertyId = property.Id;
            otherPropertyId = otherProperty.Id;
        });
        using var client = factory.CreateAuthenticatedClient(
            TestDataBuilder.AuditUserId,
            ApplicationRoles.Admin);

        var details = await client.GetStringAsync($"/Project/Get/{propertyId}");
        Assert.Contains("Bank Accounts", details);
        Assert.Contains($"projectId={propertyId}", details);

        var createPage = await client.GetStringAsync("/Project/Create");
        Assert.Contains("data-open-bank-account-modal", createPage);
        Assert.Contains("data-bank-account-modal", createPage);
        Assert.DoesNotContain("partial-navigation.js", createPage);
        Assert.DoesNotContain("id=\"app-page-body\"", createPage);
        Assert.DoesNotContain("data-app-navigation-progress", createPage);
        var editPage = await client.GetStringAsync($"/Project/Edit/{propertyId}");
        Assert.Contains($"data-project-id=\"{propertyId}\"", editPage);

        var modalRoute = $"/BankAccount/Create?projectId={propertyId}&modal=true";
        var modalResponse = await client.GetAsync(modalRoute);
        var modalHtml = await modalResponse.Content.ReadAsStringAsync();
        Assert.True(modalResponse.IsSuccessStatusCode, modalHtml);
        Assert.Contains("data-bank-account-modal-form", modalHtml);
        Assert.Contains("onsubmit=\"return false;\"", modalHtml);
        Assert.Matches("<button[^>]*type=\"button\"[^>]*data-bank-account-modal-submit", modalHtml);
        Assert.Contains("name=\"Modal\"", modalHtml);
        Assert.DoesNotContain("Bank Account Owner", modalHtml);
        Assert.DoesNotContain("belongs to", modalHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<!DOCTYPE html>", modalHtml);
        var token = WebUtility.HtmlDecode(AntiforgeryTokenRegex().Match(modalHtml).Groups[1].Value);
        var response = await client.PostAsync("/BankAccount/Create", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("ProjectId", propertyId.ToString()),
            new("Modal", "true"),
            new("AccountName", "Scoped Property Account"),
            new("AccountValue", "250.00")
        ]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(payload.RootElement.GetProperty("succeeded").GetBoolean());
        var accountId = payload.RootElement.GetProperty("account").GetProperty("id").GetInt32();
        await factory.WithDbContextAsync(async context =>
        {
            var property = await context.Projects.AsNoTracking().SingleAsync(item => item.Id == propertyId);
            Assert.Null(property.BankAccountsId);
        });
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/BankAccount/Get/{accountId}?projectId={propertyId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/BankAccount/Get/{accountId}?projectId={otherPropertyId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/BankAccount/Edit/{accountId}?projectId={otherPropertyId}")).StatusCode);
    }

    [Fact]
    public async Task PropertyCreate_ValidationFailurePreservesInlineCreatedBankAccountSelection()
    {
        using var factory = new CustomWebApplicationFactory();
        await SeedOwnerAsync(factory);
        using var client = factory.CreateAuthenticatedClient(
            TestDataBuilder.AuditUserId,
            ApplicationRoles.Admin);

        var accountId = await CreateInlineAccountAsync(client, null, "Create Pending Account");
        var token = await GetAntiforgeryTokenAsync(client, "/Project/Create");
        var response = await client.PostAsync("/Project/Create", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("Name", string.Empty),
            new("Address", "Pending property address"),
            new("Emirates", "0"),
            new("TypeOfProject", "2"),
            new("NoofUnits", "10"),
            new("ElectricityAndWaterAccounts[0]", "EW-100"),
            new("BankAccountId", accountId.ToString())
        ]));

        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches(
            $"<option[^>]*value=\"{accountId}\"[^>]*selected=\"selected\"",
            html);
    }

    [Fact]
    public async Task PropertyEdit_InlineAccountIsAssignedOnlyWhenPropertyIsSaved()
    {
        using var factory = new CustomWebApplicationFactory();
        var ownerId = await SeedOwnerAsync(factory);
        var propertyId = 0;
        var originalAccountId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            var originalAccount = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Original Property Account",
                AccountValue = 0m
            });
            var property = TestDataBuilder.Project("Property Awaiting Edit");
            property.OwnerId = ownerId;
            property.BankAccounts = originalAccount;
            context.Add(property);
            await context.SaveChangesAsync();
            propertyId = property.Id;
            originalAccountId = originalAccount.Id;
        });
        using var client = factory.CreateAuthenticatedClient(
            TestDataBuilder.AuditUserId,
            ApplicationRoles.Admin);

        var pendingAccountId = await CreateInlineAccountAsync(
            client,
            propertyId,
            "Pending Edit Account");

        await factory.WithDbContextAsync(async context =>
        {
            var unchanged = await context.Projects.AsNoTracking().SingleAsync(item => item.Id == propertyId);
            Assert.Equal(originalAccountId, unchanged.BankAccountsId);
        });

        var token = await GetAntiforgeryTokenAsync(client, $"/Project/Edit/{propertyId}");
        var response = await client.PostAsync("/Project/Edit", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("Id", propertyId.ToString()),
            new("Name", "Property Awaiting Edit"),
            new("Address", "Test address"),
            new("Emirates", "0"),
            new("TypeOfProject", "2"),
            new("NoofUnits", "20"),
            new("ElectricityAndWaterAccounts[0]", "EW-200"),
            new("BankAccountId", pendingAccountId.ToString())
        ]));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await factory.WithDbContextAsync(async context =>
        {
            var saved = await context.Projects.AsNoTracking().SingleAsync(item => item.Id == propertyId);
            Assert.Equal(pendingAccountId, saved.BankAccountsId);
        });
    }

    [Fact]
    public async Task Create_DuplicateAccountNameDoesNotCreateAnotherRecord()
    {
        using var factory = new CustomWebApplicationFactory();
        await SeedOwnerAsync(factory);
        using var client = factory.CreateAuthenticatedClient(
            TestDataBuilder.AuditUserId,
            ApplicationRoles.Admin);
        var token = await GetAntiforgeryTokenAsync(client, "/BankAccount/Create");

        FormUrlEncodedContent Form() => new(
        [
            new("__RequestVerificationToken", token),
            new("AccountName", "Unique Operating Account"),
            new("AccountValue", "500.00")
        ]);
        var first = await client.PostAsync("/BankAccount/Create", Form());
        var duplicate = await client.PostAsync("/BankAccount/Create", Form());

        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        await factory.WithDbContextAsync(async context =>
            Assert.Equal(1, await context.BankAccounts.CountAsync(
                account => account.AccountName == "Unique Operating Account")));
    }

    private static async Task<int> SeedOwnerAsync(CustomWebApplicationFactory factory)
    {
        var ownerId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Bank Account Owner");
            context.Owners.Add(owner);
            await context.SaveChangesAsync();
            ownerId = owner.Id;
        });
        return ownerId;
    }

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string route)
    {
        var html = await client.GetStringAsync(route);
        var match = AntiforgeryTokenRegex().Match(html);
        Assert.True(match.Success, $"No anti-forgery token was rendered by {route}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static async Task<int> CreateInlineAccountAsync(
        HttpClient client,
        int? propertyId,
        string accountName)
    {
        var route = "/BankAccount/Create?modal=true"
                    + (propertyId.HasValue ? $"&projectId={propertyId.Value}" : string.Empty);
        var modalHtml = await client.GetStringAsync(route);
        var token = WebUtility.HtmlDecode(
            AntiforgeryTokenRegex().Match(modalHtml).Groups[1].Value);
        var fields = new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", token),
            new("Modal", "true"),
            new("AccountName", accountName),
            new("AccountValue", "0")
        };
        if (propertyId.HasValue)
            fields.Add(new("ProjectId", propertyId.Value.ToString()));

        var response = await client.PostAsync(
            "/BankAccount/Create",
            new FormUrlEncodedContent(fields));
        response.EnsureSuccessStatusCode();
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("account").GetProperty("id").GetInt32();
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex AntiforgeryTokenRegex();
}
