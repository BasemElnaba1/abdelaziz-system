using System.Net;
using System.Text.RegularExpressions;
using HossamFullAuth.Models;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Services;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Accounts;

public sealed partial class DefaultAdminAccountsTests
{
    [Theory]
    [InlineData("Hossamelnaba@realstate.com", "Hossam@2026!")]
    [InlineData("Ahmed@realstate.com", "Ahmed@2026!")]
    public async Task SeedService_CreatesDefaultAdminAccounts_WithFullAdminAccess(
        string email,
        string password)
    {
        using var factory = new CustomWebApplicationFactory();

        // Trigger a second idempotent seed pass to confirm no duplicate/error on restart.
        await SeedService.SeedData(factory.Services);

        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
        var user = await userManager.FindByEmailAsync(email);

        Assert.NotNull(user);
        Assert.True(user!.EmailConfirmed);
        Assert.True(await userManager.CheckPasswordAsync(user, password));
        Assert.True(await userManager.IsInRoleAsync(user, ApplicationRoles.Admin));

        using var anonymousClient = factory.CreateUnauthenticatedClient();
        var loginPage = await anonymousClient.GetStringAsync("/Account/Login");
        var tokenMatch = AntiforgeryTokenRegex().Match(loginPage);
        Assert.True(tokenMatch.Success);

        var loginResponse = await anonymousClient.PostAsync("/Account/Login", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", WebUtility.HtmlDecode(tokenMatch.Groups[1].Value)),
            new("Email", email),
            new("Password", password),
            new("RememberMe", "false")
        ]));

        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);
        Assert.Equal("/Dashboard", loginResponse.Headers.Location?.OriginalString);

        using var adminClient = factory.CreateAuthenticatedClient(user.Id, ApplicationRoles.Admin);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/Dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/FinancialReconciliation")).StatusCode);
    }

    [Fact]
    public async Task SeedService_UnlocksAndSyncsPassword_WhenDefaultAdminAlreadyExistsInDatabase()
    {
        using var factory = new CustomWebApplicationFactory();

        using (var scope = factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();

            var hossam = await userManager.FindByEmailAsync("Hossamelnaba@realstate.com");
            Assert.NotNull(hossam);
            hossam!.EmailConfirmed = false;
            Assert.True((await userManager.UpdateAsync(hossam)).Succeeded);
            Assert.True((await userManager.SetLockoutEndDateAsync(hossam, DateTimeOffset.MaxValue)).Succeeded);
            Assert.True((await userManager.RemovePasswordAsync(hossam)).Succeeded);

            var ahmed = await userManager.FindByEmailAsync("Ahmed@realstate.com");
            Assert.NotNull(ahmed);
            Assert.True((await userManager.RemovePasswordAsync(ahmed!)).Succeeded);
            Assert.True((await userManager.AddPasswordAsync(ahmed, "OldOwnerPassword123!")).Succeeded);
        }

        await SeedService.SeedData(factory.Services);

        using (var scope = factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
            foreach (var (email, password) in new[]
            {
                ("Hossamelnaba@realstate.com", "Hossam@2026!"),
                ("Ahmed@realstate.com", "Ahmed@2026!")
            })
            {
                var user = await userManager.FindByEmailAsync(email);
                Assert.NotNull(user);
                Assert.True(user!.EmailConfirmed);
                Assert.Null(user.LockoutEnd);
                Assert.True(await userManager.IsInRoleAsync(user, ApplicationRoles.Admin));
                Assert.True(await userManager.CheckPasswordAsync(user, password));

                using var anonymousClient = factory.CreateUnauthenticatedClient();
                var loginPage = await anonymousClient.GetStringAsync("/Account/Login");
                var token = WebUtility.HtmlDecode(AntiforgeryTokenRegex().Match(loginPage).Groups[1].Value);
                var loginResponse = await anonymousClient.PostAsync("/Account/Login", new FormUrlEncodedContent(
                [
                    new("__RequestVerificationToken", token),
                    new("Email", email),
                    new("Password", password),
                    new("RememberMe", "false")
                ]));

                Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);
                Assert.Equal("/Dashboard", loginResponse.Headers.Location?.OriginalString);
            }
        }
    }

    [GeneratedRegex(@"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""")]
    private static partial Regex AntiforgeryTokenRegex();
}
