using System.Net;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Security;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using HossamFullAuth.Services.FileStorage;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.Tests.Integration.Authorization;

public sealed class AuthorizationTests
{
    [Theory]
    [InlineData("/Contract")]
    [InlineData("/Payment")]
    [InlineData("/Expenses")]
    [InlineData("/Owner")]
    [InlineData("/Project")]
    [InlineData("/Unit")]
    [InlineData("/Tenant")]
    [InlineData("/Supplier")]
    public async Task AnonymousUser_CannotAccessOperationalOrFinancialModules(string path)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateUnauthenticatedClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task LoginAndOwnerActivationRemainAnonymous()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateUnauthenticatedClient();

        var login = await client.GetAsync("/Account/Login");
        var activation = await client.GetAsync("/Account/ActivateOwnerAccount");

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, activation.StatusCode);
    }

    [Fact]
    public async Task AnonymousUser_CanOpenNormalUserRegistrationPage()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateUnauthenticatedClient();

        var response = await client.GetAsync("/Account/Register");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(ApplicationRoles.Admin)]
    [InlineData(ApplicationRoles.Employee)]
    public async Task StaffRole_CanAccessOperationalDashboard(string role)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient($"{role}-user", role);

        var response = await client.GetAsync("/Dashboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Owner_CanAccessOwnProject_ButNotAnotherOwnersProject()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedOwnerPortfoliosAsync(factory);
        using var client = factory.CreateAuthenticatedClient(seeded.OwnerAUserId, ApplicationRoles.Owner);

        var ownProject = await client.GetAsync($"/OwnerDashboard/Project/{seeded.ProjectAId}");
        var otherProject = await client.GetAsync($"/OwnerDashboard/Project/{seeded.ProjectBId}");

        Assert.Equal(HttpStatusCode.OK, ownProject.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherProject.StatusCode);
    }

    [Fact]
    public async Task Owner_CannotAccessInternalStaffModule()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient("owner-a", ApplicationRoles.Owner);

        var response = await client.GetAsync("/Contract");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Owner_BrowserNavigationToInternalModule_ReturnsToOwnerDashboard()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient("owner-a", ApplicationRoles.Owner);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Owner");
        request.Headers.Add("Sec-Fetch-Mode", "navigate");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/OwnerDashboard", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task UnitFinancialHistory_RequiresStaffRole()
    {
        using var factory = new CustomWebApplicationFactory();
        var unitId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var project = TestDataBuilder.Project("Authorized Report Project");
            context.Projects.Add(project);
            await context.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id, "AUTH-U-1");
            context.Units.Add(unit);
            await context.SaveChangesAsync();
            unitId = unit.Id;
        });
        using var anonymous = factory.CreateUnauthenticatedClient();
        using var owner = factory.CreateAuthenticatedClient("owner-a", ApplicationRoles.Owner);
        using var employee = factory.CreateAuthenticatedClient("employee-a", ApplicationRoles.Employee);

        var anonymousResponse = await anonymous.GetAsync($"/Report/Unit/{unitId}");
        var ownerResponse = await owner.GetAsync($"/Report/Unit/{unitId}");
        var employeeResponse = await employee.GetAsync($"/Report/Unit/{unitId}");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ownerResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, employeeResponse.StatusCode);
    }

    [Fact]
    public async Task AttachmentDownload_RejectsAnonymousAndOwnerUsers()
    {
        using var factory = new CustomWebApplicationFactory();
        using var anonymous = factory.CreateUnauthenticatedClient();
        using var owner = factory.CreateAuthenticatedClient("owner-a", ApplicationRoles.Owner);

        var anonymousResponse = await anonymous.GetAsync("/attachments/contracts/1/signed");
        var ownerResponse = await owner.GetAsync("/attachments/contracts/1/signed");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ownerResponse.StatusCode);
    }

    [Fact]
    public async Task AttachmentDownload_AllowsAuthorizedStaffForExistingBusinessRecord()
    {
        using var factory = new CustomWebApplicationFactory();
        var storage = factory.Services.GetRequiredService<IFileStorageService>();
        var stream = new MemoryStream("test attachment"u8.ToArray());
        var file = new FormFile(stream, 0, stream.Length, "file", "contract.pdf")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/pdf"
        };
        var key = storage.Save(file, "contracts");
        var contractId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var project = TestDataBuilder.Project("Attachment Project");
            var tenant = TestDataBuilder.Tenant("attachment");
            var deposit = TestDataBuilder.Deposit();
            context.AddRange(project, tenant, deposit);
            await context.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id, "ATT-1");
            context.Units.Add(unit);
            await context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(
                unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            contract.SignAtt = key;
            context.Contracts.Add(contract);
            await context.SaveChangesAsync();
            contractId = contract.Id;
        });
        using var client = factory.CreateAuthenticatedClient("employee", ApplicationRoles.Employee);

        var response = await client.GetAsync($"/attachments/contracts/{contractId}/signed");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
    }

    [Fact]
    public async Task ProjectDelete_GetOnlyDisplaysConfirmation_AndPostRequiresAntiforgeryToken()
    {
        using var factory = new CustomWebApplicationFactory();
        int projectId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var project = TestDataBuilder.Project("Delete safety");
            context.Projects.Add(project);
            await context.SaveChangesAsync();
            projectId = project.Id;
        });
        using var client = factory.CreateAuthenticatedClient("admin", ApplicationRoles.Admin);

        var get = await client.GetAsync($"/Project/Delete/{projectId}");
        var post = await client.PostAsync($"/Project/Delete/{projectId}", new FormUrlEncodedContent([]));

        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, post.StatusCode);
        await factory.WithDbContextAsync(async context =>
            Assert.False(await context.Projects.Where(project => project.Id == projectId)
                .Select(project => project.IsDeleted).SingleAsync()));
    }

    private static async Task<OwnerPortfolioIds> SeedOwnerPortfoliosAsync(CustomWebApplicationFactory factory)
    {
        var result = new OwnerPortfolioIds();
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var ownerAUser = TestDataBuilder.User("owner-a-user", "owner-a@example.test");
            var ownerBUser = TestDataBuilder.User("owner-b-user", "owner-b@example.test");
            context.Users.AddRange(ownerAUser, ownerBUser);
            await context.SaveChangesAsync();

            var ownerA = TestDataBuilder.Owner(ownerAUser.Id, "Owner A");
            var ownerB = TestDataBuilder.Owner(ownerBUser.Id, "Owner B");
            var projectA = TestDataBuilder.Project("Project A");
            var projectB = TestDataBuilder.Project("Project B");
            context.AddRange(ownerA, ownerB, projectA, projectB);
            await context.SaveChangesAsync();
            context.ProjectOwners.AddRange(
                new ProjectOwner { OwnerId = ownerA.Id, ProjectId = projectA.Id, OwnershipPercentage = 100 },
                new ProjectOwner { OwnerId = ownerB.Id, ProjectId = projectB.Id, OwnershipPercentage = 100 });
            context.Units.AddRange(
                TestDataBuilder.Unit(projectA.Id, "A-1"),
                TestDataBuilder.Unit(projectB.Id, "B-1"));
            await context.SaveChangesAsync();

            result = new OwnerPortfolioIds(ownerAUser.Id, projectA.Id, projectB.Id);
        });
        return result;
    }

    private sealed record OwnerPortfolioIds(
        string OwnerAUserId = "",
        int ProjectAId = 0,
        int ProjectBId = 0);
}
