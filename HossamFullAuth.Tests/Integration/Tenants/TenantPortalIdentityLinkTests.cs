using System.Net;
using System.Text.RegularExpressions;
using HossamFullAuth.Data;
using HossamFullAuth.Models;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Tenant;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Tenants;

public sealed class TenantPortalIdentityLinkTests
{
    [Fact]
    public async Task Registration_RemainsPendingAndAppearsInEmployeeNotifications()
    {
        using var factory = new CustomWebApplicationFactory();
        const string employeeId = "registration-notification-employee";
        const string portalEmail = "new-portal-request@example.test";
        const string password = "PortalPass123!";
        await CreateIdentityUserAsync(
            factory,
            employeeId,
            "registration-notification-employee@example.test",
            ApplicationRoles.Employee);
        using var registration = factory.CreateUnauthenticatedClient();
        var token = await GetAntiforgeryTokenAsync(registration, "/Account/Register");
        var requestedAfter = DateTime.UtcNow.AddSeconds(-1);

        var response = await registration.PostAsync("/Account/Register", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("FullName", "New Portal Request"),
            new("Email", portalEmail),
            new("Password", password),
            new("ConfirmPassword", password)
        ]));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", response.Headers.Location?.OriginalString);
        await factory.WithDbContextAsync(async context =>
        {
            var user = await context.Users.SingleAsync(item => item.Email == portalEmail);
            Assert.True(user.PortalAccessRequestedAt >= requestedAfter);
            Assert.False(await context.Tenants.AnyAsync(item => item.ApplicationUserId == user.Id));
        });
        using var employee = factory.CreateAuthenticatedClient(employeeId, ApplicationRoles.Employee);
        var navbar = await employee.GetStringAsync("/Home/Privacy");
        Assert.Contains("Tenant account approvals: 1 pending", navbar);
        Assert.Contains(portalEmail, navbar);
    }

    [Fact]
    public async Task Approval_RequiresRelevantContract()
    {
        using var factory = new CustomWebApplicationFactory();
        const string employeeId = "portal-contract-employee";
        const string portalUserId = "portal-contract-user";
        await CreateIdentityUserAsync(
            factory,
            employeeId,
            "portal-contract-employee@example.test",
            ApplicationRoles.Employee);
        await CreateIdentityUserAsync(
            factory,
            portalUserId,
            "portal-contract-user@example.test",
            ApplicationRoles.User);
        var tenantId = await CreateTenantAsync(factory, "portal-contract-required");
        using var employee = factory.CreateAuthenticatedClient(employeeId, ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(employee, "/Tenant/PortalAccess");
        employee.DefaultRequestHeaders.Add("X-Requested-With", "XMLHttpRequest");

        var response = await employee.PostAsync("/Tenant/ApprovePortalAccess", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("applicationUserId", portalUserId),
            new("tenantId", tenantId.ToString())
        ]));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("no active or renewed contract", body, StringComparison.OrdinalIgnoreCase);
        await factory.WithDbContextAsync(async context =>
            Assert.Null(await context.Tenants
                .Where(item => item.Id == tenantId)
                .Select(item => item.ApplicationUserId)
                .SingleAsync()));
    }

    [Fact]
    public async Task PortalAccessWorkflow_RequiresStaffRoleAndAntiforgeryToken()
    {
        using var factory = new CustomWebApplicationFactory();
        using var anonymous = factory.CreateUnauthenticatedClient();
        using var owner = factory.CreateAuthenticatedClient("portal-access-owner", ApplicationRoles.Owner);
        using var employee = factory.CreateAuthenticatedClient("portal-access-employee", ApplicationRoles.Employee);

        var anonymousReview = await anonymous.GetAsync("/Tenant/PortalAccess");
        var ownerReview = await owner.GetAsync("/Tenant/PortalAccess");
        var missingToken = await employee.PostAsync(
            "/Tenant/RejectPortalAccess",
            new FormUrlEncodedContent([new("applicationUserId", "any-user")]));

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousReview.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ownerReview.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);
    }

    [Fact]
    public async Task Employee_CanReviewContractAndApprovePendingPortalRequest()
    {
        using var factory = new CustomWebApplicationFactory();
        const string employeeId = "portal-review-employee";
        const string portalUserId = "portal-review-user";
        const string portalEmail = "portal-review@example.test";
        await CreateIdentityUserAsync(factory, employeeId, "portal-review-employee@example.test", ApplicationRoles.Employee);
        await CreateIdentityUserAsync(factory, portalUserId, portalEmail, ApplicationRoles.User);
        var seeded = await CreateTenantWithContractAsync(factory, "portal-review", portalEmail);
        using var employee = factory.CreateAuthenticatedClient(employeeId, ApplicationRoles.Employee);

        var navbar = await employee.GetStringAsync("/Home/Privacy");
        var page = await employee.GetStringAsync("/Tenant/PortalAccess");
        var review = await employee.GetStringAsync(
            $"/Tenant/PortalAccessReview?applicationUserId={portalUserId}&tenantId={seeded.TenantId}");

        Assert.Contains("Tenant account approvals: 1 pending", navbar);
        Assert.Contains(portalEmail, navbar);
        Assert.Contains("Requested", navbar);
        Assert.Contains("Review", navbar);
        Assert.Contains("Review &amp; Link", page);
        Assert.Contains(seeded.ProjectName, review);
        Assert.Contains(seeded.UnitName, review);
        Assert.Contains(seeded.ContractNumber, review);
        Assert.Contains("Contract verified", review);

        var token = await GetAntiforgeryTokenAsync(employee, "/Tenant/PortalAccess");
        employee.DefaultRequestHeaders.Add("X-Requested-With", "XMLHttpRequest");
        var approve = await employee.PostAsync("/Tenant/ApprovePortalAccess", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("applicationUserId", portalUserId),
            new("tenantId", seeded.TenantId.ToString())
        ]));
        var approvedRow = await approve.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
        Assert.Contains(">Approved</span>", approvedRow);
        await factory.WithDbContextAsync(async context =>
            Assert.Equal(portalUserId, await context.Tenants
                .Where(item => item.Id == seeded.TenantId)
                .Select(item => item.ApplicationUserId)
                .SingleAsync()));
        using var approvedUser = factory.CreateAuthenticatedClient(portalUserId, ApplicationRoles.User);
        Assert.Equal(HttpStatusCode.OK, (await approvedUser.GetAsync("/TenantPortal")).StatusCode);

        var refreshedNavbar = await employee.GetStringAsync("/Home/Privacy");
        Assert.Contains("Tenant account approvals: 0 pending", refreshedNavbar);
        Assert.DoesNotContain(portalEmail, refreshedNavbar);
    }

    [Fact]
    public async Task Login_AllowsApprovedAccountAndBlocksPendingAndRejectedAccounts()
    {
        using var factory = new CustomWebApplicationFactory();
        const string password = "PortalPass123!";
        const string approvedEmail = "login-approved@example.test";
        const string pendingEmail = "login-pending@example.test";
        const string rejectedEmail = "login-rejected@example.test";
        await CreateIdentityUserWithPasswordAsync(
            factory, "login-approved", approvedEmail, password, ApplicationRoles.User);
        await CreateIdentityUserWithPasswordAsync(
            factory, "login-pending", pendingEmail, password, ApplicationRoles.User);
        await CreateIdentityUserWithPasswordAsync(
            factory, "login-rejected", rejectedEmail, password);
        await CreateTenantAsync(factory, "login-approved", "login-approved");

        using var approvedClient = factory.CreateUnauthenticatedClient();
        var approvedLogin = await PostLoginAsync(approvedClient, approvedEmail, password);
        Assert.Equal(HttpStatusCode.Redirect, approvedLogin.StatusCode);
        Assert.Equal("/TenantPortal", approvedLogin.Headers.Location?.OriginalString);

        using var pendingClient = factory.CreateUnauthenticatedClient();
        var pendingLogin = await PostLoginAsync(pendingClient, pendingEmail, password);
        Assert.Equal(HttpStatusCode.OK, pendingLogin.StatusCode);
        Assert.Contains("pending administrator approval or has been rejected",
            await pendingLogin.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);

        using var rejectedClient = factory.CreateUnauthenticatedClient();
        var rejectedLogin = await PostLoginAsync(rejectedClient, rejectedEmail, password);
        Assert.Equal(HttpStatusCode.OK, rejectedLogin.StatusCode);
        Assert.Contains("pending administrator approval or has been rejected",
            await rejectedLogin.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AdminApprovalAndRejection_UpdateExistingRoleLinkAndPortalAccess()
    {
        using var factory = new CustomWebApplicationFactory();
        const string adminId = "portal-approval-admin";
        const string userId = "portal-approval-user";
        await CreateIdentityUserAsync(factory, adminId, "portal-approval-admin@example.test", ApplicationRoles.Admin);
        await CreateIdentityUserAsync(factory, userId, "portal-approval-user@example.test", ApplicationRoles.User);
        var tenantId = (await CreateTenantWithContractAsync(
            factory,
            "portal-approval",
            "portal-approval-user@example.test")).TenantId;
        using var admin = factory.CreateAuthenticatedClient(adminId, ApplicationRoles.Admin);
        var token = await GetAntiforgeryTokenAsync(admin, "/Tenant/PortalAccess");

        var approve = await admin.PostAsync("/Tenant/ApprovePortalAccess", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("applicationUserId", userId),
            new("tenantId", tenantId.ToString())
        ]));

        Assert.Equal(HttpStatusCode.Redirect, approve.StatusCode);
        await factory.WithDbContextAsync(async context =>
            Assert.Equal(userId, await context.Tenants
                .Where(item => item.Id == tenantId)
                .Select(item => item.ApplicationUserId)
                .SingleAsync()));
        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
            var user = await manager.FindByIdAsync(userId);
            Assert.NotNull(user);
            Assert.True(await manager.IsInRoleAsync(user, ApplicationRoles.User));
        }
        using var approvedUser = factory.CreateAuthenticatedClient(userId, ApplicationRoles.User);
        Assert.Equal(HttpStatusCode.OK, (await approvedUser.GetAsync("/TenantPortal")).StatusCode);

        token = await GetAntiforgeryTokenAsync(admin, "/Tenant/PortalAccess");
        var reject = await admin.PostAsync("/Tenant/RejectPortalAccess", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("applicationUserId", userId)
        ]));

        Assert.Equal(HttpStatusCode.Redirect, reject.StatusCode);
        await factory.WithDbContextAsync(async context =>
            Assert.Null(await context.Tenants
                .Where(item => item.Id == tenantId)
                .Select(item => item.ApplicationUserId)
                .SingleAsync()));
        using (var scope = factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
            var user = await manager.FindByIdAsync(userId);
            Assert.NotNull(user);
            Assert.False(await manager.IsInRoleAsync(user, ApplicationRoles.User));
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await approvedUser.GetAsync("/TenantPortal")).StatusCode);
    }

    [Fact]
    public async Task PortalAccessPage_FiltersEachStatusBeforeRendering()
    {
        using var factory = new CustomWebApplicationFactory();
        const string adminId = "portal-status-admin";
        const string pendingId = "portal-status-pending";
        const string approvedId = "portal-status-approved";
        const string rejectedId = "portal-status-rejected";
        await CreateIdentityUserAsync(factory, adminId, "portal-status-admin@example.test", ApplicationRoles.Admin);
        await CreateIdentityUserAsync(factory, pendingId, "portal-status-pending@example.test", ApplicationRoles.User);
        await CreateIdentityUserAsync(factory, approvedId, "portal-status-approved@example.test", ApplicationRoles.User);
        await CreateIdentityUserAsync(factory, rejectedId, "portal-status-rejected@example.test");
        await CreateTenantAsync(factory, "portal-status-approved", approvedId);
        using var admin = factory.CreateAuthenticatedClient(adminId, ApplicationRoles.Admin);

        var html = await admin.GetStringAsync("/Tenant/PortalAccess");

        Assert.Contains(">Pending</span>", html);
        Assert.DoesNotContain($"id=\"portal-account-{approvedId}\"", html);
        Assert.DoesNotContain($"id=\"portal-account-{rejectedId}\"", html);
        Assert.Contains(">Approved</span>", await admin.GetStringAsync("/Tenant/PortalAccess?status=approved"));
        Assert.Contains(">Rejected</span>", await admin.GetStringAsync("/Tenant/PortalAccess?status=rejected"));
        Assert.Contains("Approve", html);
        Assert.Contains("Reject", html);
    }

    [Fact]
    public async Task AdminNavbar_ShowsPendingTenantAccountAndPreselectsExactEmailMatch()
    {
        using var factory = new CustomWebApplicationFactory();
        const string adminId = "tenant-notification-admin";
        const string portalUserId = "tenant-notification-user";
        const string portalEmail = "tenant-notification@example.test";
        await CreateIdentityUserAsync(
            factory,
            adminId,
            "tenant-notification-admin@example.test",
            ApplicationRoles.Admin);
        await CreateIdentityUserAsync(
            factory,
            portalUserId,
            portalEmail,
            ApplicationRoles.User);
        var tenantId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var tenant = TestDataBuilder.Tenant("notification-match");
            tenant.Email = portalEmail;
            context.Tenants.Add(tenant);
            await context.SaveChangesAsync();
            tenantId = tenant.Id;
        });
        using var client = factory.CreateAuthenticatedClient(adminId, ApplicationRoles.Admin);

        var navbarHtml = await client.GetStringAsync("/Home/Privacy");
        var reviewHtml = await client.GetStringAsync(
            $"/Tenant/LinkIdentity/{tenantId}?applicationUserId={portalUserId}");

        Assert.Contains("Tenant account approvals: 1 pending", navbarHtml);
        Assert.Contains(portalEmail, navbarHtml);
        Assert.Contains($"value=\"{portalUserId}\" selected=\"selected\"", reviewHtml);
    }

    [Fact]
    public async Task LinkedUser_ResolvesOnlyItsTenant()
    {
        using var factory = new CustomWebApplicationFactory();
        var userId = "tenant-user-a";
        var tenantAId = 0;
        var tenantBId = 0;
        await CreateIdentityUserAsync(factory, userId, "tenant-a-user@example.test", ApplicationRoles.User);
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var tenantA = TestDataBuilder.Tenant("portal-a");
            tenantA.ApplicationUserId = userId;
            var tenantB = TestDataBuilder.Tenant("portal-b");
            context.Tenants.AddRange(tenantA, tenantB);
            await context.SaveChangesAsync();
            tenantAId = tenantA.Id;
            tenantBId = tenantB.Id;

            var resolver = new CurrentTenantService(
                context,
                new TestCurrentUser(userId, ApplicationRoles.User));
            var resolved = await resolver.GetCurrentTenantAsync();

            Assert.NotNull(resolved);
            Assert.Equal(tenantAId, resolved.Id);
            Assert.True(await resolver.CanAccessTenantAsync(tenantAId));
            Assert.False(await resolver.CanAccessTenantAsync(tenantBId));
        });

        using var client = factory.CreateAuthenticatedClient(userId, ApplicationRoles.User);
        var portalResponse = await client.GetAsync("/TenantPortal");
        Assert.Equal(HttpStatusCode.OK, portalResponse.StatusCode);
        Assert.Contains("Tenant portal", await portalResponse.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UnlinkedNormalUser_IsDeniedWithClearMessage()
    {
        using var factory = new CustomWebApplicationFactory();
        await CreateIdentityUserAsync(
            factory,
            "unlinked-tenant-user",
            "unlinked-tenant-user@example.test",
            ApplicationRoles.User);
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var sameEmailTenant = TestDataBuilder.Tenant("same-email-unlinked");
            sameEmailTenant.Email = "unlinked-tenant-user@example.test";
            context.Tenants.Add(sameEmailTenant);
            await context.SaveChangesAsync();
        });
        using var client = factory.CreateAuthenticatedClient(
            "unlinked-tenant-user",
            ApplicationRoles.User);

        var response = await client.GetAsync("/TenantPortal");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(ICurrentTenantService.UnlinkedAccountMessage, body);
    }

    [Fact]
    public async Task ExistingTenant_WithNullApplicationUserId_RemainsValid()
    {
        using var factory = new CustomWebApplicationFactory();
        var tenantId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var tenant = TestDataBuilder.Tenant("legacy-null");
            context.Tenants.Add(tenant);
            await context.SaveChangesAsync();
            tenantId = tenant.Id;
        });

        await factory.WithDbContextAsync(async context =>
        {
            var tenant = await context.Tenants.SingleAsync(item => item.Id == tenantId);
            Assert.Null(tenant.ApplicationUserId);
        });
    }

    [Fact]
    public async Task UniqueIndex_RejectsOneIdentityUserLinkedToMultipleTenants()
    {
        using var factory = new CustomWebApplicationFactory();
        const string userId = "duplicate-tenant-user";
        await CreateIdentityUserAsync(
            factory,
            userId,
            "duplicate-tenant-user@example.test",
            ApplicationRoles.User);

        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var first = TestDataBuilder.Tenant("unique-first");
            first.ApplicationUserId = userId;
            var second = TestDataBuilder.Tenant("unique-second");
            context.Tenants.AddRange(first, second);
            await context.SaveChangesAsync();

            second.ApplicationUserId = userId;
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());

            context.ChangeTracker.Clear();
            Assert.Null(await context.Tenants
                .Where(item => item.Id == second.Id)
                .Select(item => item.ApplicationUserId)
                .SingleAsync());
        });
    }

    [Fact]
    public async Task DeletingLinkedIdentityUser_DoesNotCascadeDeleteTenant()
    {
        using var factory = new CustomWebApplicationFactory();
        const string userId = "restricted-delete-user";
        await CreateIdentityUserAsync(
            factory,
            userId,
            "restricted-delete-user@example.test",
            ApplicationRoles.User);

        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var tenant = TestDataBuilder.Tenant("restricted-delete");
            tenant.ApplicationUserId = userId;
            context.Tenants.Add(tenant);
            await context.SaveChangesAsync();
            var tenantId = tenant.Id;

            // Verify the database FK itself, without EF relationship fix-up
            // nulling an optional FK on an already tracked dependent.
            context.ChangeTracker.Clear();
            var user = await context.Users.SingleAsync(item => item.Id == userId);
            context.Users.Remove(user);
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());

            context.ChangeTracker.Clear();
            Assert.True(await context.Tenants.AnyAsync(item => item.Id == tenantId));
            Assert.True(await context.Users.AnyAsync(item => item.Id == userId));
        });
    }

    [Theory]
    [InlineData(ApplicationRoles.Admin)]
    [InlineData(ApplicationRoles.Employee)]
    public async Task Staff_CanLinkExistingNormalUserToTenant(string staffRole)
    {
        using var factory = new CustomWebApplicationFactory();
        var staffId = $"{staffRole.ToLowerInvariant()}-tenant-link";
        var portalUserId = $"portal-user-{staffRole.ToLowerInvariant()}";
        await CreateIdentityUserAsync(factory, staffId, $"{staffId}@example.test", staffRole);
        await CreateIdentityUserAsync(
            factory,
            portalUserId,
            $"{portalUserId}@example.test",
            ApplicationRoles.User);
        var tenantId = (await CreateTenantWithContractAsync(
            factory,
            $"link-{staffRole}",
            $"portal-user-{staffRole.ToLowerInvariant()}@example.test")).TenantId;
        var identityUserCount = 0;
        await factory.WithDbContextAsync(async context =>
            identityUserCount = await context.Users.CountAsync());
        using var client = factory.CreateAuthenticatedClient(staffId, staffRole);
        var token = await GetAntiforgeryTokenAsync(client, $"/Tenant/LinkIdentity/{tenantId}");

        var response = await client.PostAsync("/Tenant/LinkIdentity", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("TenantId", tenantId.ToString()),
            new("ApplicationUserId", portalUserId)
        ]));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await factory.WithDbContextAsync(async context =>
        {
            Assert.Equal(identityUserCount, await context.Users.CountAsync());
            Assert.Equal(portalUserId, await context.Tenants
                .Where(item => item.Id == tenantId)
                .Select(item => item.ApplicationUserId)
                .SingleAsync());
        });
    }

    [Fact]
    public async Task LinkingFlow_RejectsIdentityUserAlreadyLinkedToAnotherTenant()
    {
        using var factory = new CustomWebApplicationFactory();
        const string staffId = "employee-duplicate-link";
        const string portalUserId = "already-linked-user";
        await CreateIdentityUserAsync(factory, staffId, "employee-duplicate-link@example.test", ApplicationRoles.Employee);
        await CreateIdentityUserAsync(factory, portalUserId, "already-linked-user@example.test", ApplicationRoles.User);
        var firstTenantId = await CreateTenantAsync(factory, "already-linked-first", portalUserId);
        var secondTenantId = await CreateTenantAsync(factory, "already-linked-second");
        using var client = factory.CreateAuthenticatedClient(staffId, ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(client, $"/Tenant/LinkIdentity/{secondTenantId}");

        var response = await client.PostAsync("/Tenant/LinkIdentity", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("TenantId", secondTenantId.ToString()),
            new("ApplicationUserId", portalUserId)
        ]));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("already linked to another tenant", body, StringComparison.OrdinalIgnoreCase);
        await factory.WithDbContextAsync(async context =>
        {
            Assert.Equal(portalUserId, await context.Tenants
                .Where(item => item.Id == firstTenantId)
                .Select(item => item.ApplicationUserId)
                .SingleAsync());
            Assert.Null(await context.Tenants
                .Where(item => item.Id == secondTenantId)
                .Select(item => item.ApplicationUserId)
                .SingleAsync());
        });
    }

    [Fact]
    public async Task LinkingFlow_RejectsReplacingTenantExistingIdentityUser()
    {
        using var factory = new CustomWebApplicationFactory();
        const string staffId = "employee-existing-tenant-link";
        const string firstUserId = "tenant-existing-first-user";
        const string secondUserId = "tenant-existing-second-user";
        await CreateIdentityUserAsync(factory, staffId, "employee-existing-tenant-link@example.test", ApplicationRoles.Employee);
        await CreateIdentityUserAsync(factory, firstUserId, "tenant-existing-first-user@example.test", ApplicationRoles.User);
        await CreateIdentityUserAsync(factory, secondUserId, "tenant-existing-second-user@example.test", ApplicationRoles.User);
        var tenantId = await CreateTenantAsync(factory, "existing-tenant-link", firstUserId);
        using var client = factory.CreateAuthenticatedClient(staffId, ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(client, "/Tenant/Create");

        var response = await client.PostAsync("/Tenant/LinkIdentity", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("TenantId", tenantId.ToString()),
            new("ApplicationUserId", secondUserId)
        ]));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("already linked to another Identity user", body, StringComparison.OrdinalIgnoreCase);
        await factory.WithDbContextAsync(async context =>
            Assert.Equal(firstUserId, await context.Tenants
                .Where(item => item.Id == tenantId)
                .Select(item => item.ApplicationUserId)
                .SingleAsync()));
    }

    [Fact]
    public async Task OwnerAccount_CannotBeLinkedOrEnterTenantPortalByIdManipulation()
    {
        using var factory = new CustomWebApplicationFactory();
        const string employeeId = "employee-owner-link-guard";
        const string ownerId = "owner-link-guard";
        await CreateIdentityUserAsync(factory, employeeId, "employee-owner-link-guard@example.test", ApplicationRoles.Employee);
        await CreateIdentityUserAsync(factory, ownerId, "owner-link-guard@example.test", ApplicationRoles.Owner);
        var tenantId = await CreateTenantAsync(factory, "owner-link-guard");
        using var employee = factory.CreateAuthenticatedClient(employeeId, ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(employee, $"/Tenant/LinkIdentity/{tenantId}");

        var linkResponse = await employee.PostAsync("/Tenant/LinkIdentity", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("TenantId", tenantId.ToString()),
            new("ApplicationUserId", ownerId)
        ]));
        var linkBody = await linkResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, linkResponse.StatusCode);
        Assert.Contains("must have only normal-user portal access", linkBody, StringComparison.OrdinalIgnoreCase);
        await factory.WithDbContextAsync(async context =>
        {
            var tenant = await context.Tenants.SingleAsync(item => item.Id == tenantId);
            Assert.Null(tenant.ApplicationUserId);

            // Even if a privileged database operation creates a bad link, the
            // portal's exclusive normal-User policy and resolver still reject it.
            tenant.ApplicationUserId = ownerId;
            await context.SaveChangesAsync();
        });

        using var owner = factory.CreateAuthenticatedClient(ownerId, ApplicationRoles.Owner);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/TenantPortal")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await owner.GetAsync($"/Tenant/LinkIdentity/{tenantId}")).StatusCode);
    }

    [Fact]
    public async Task NormalUser_CannotUseStaffLinkingFlow()
    {
        using var factory = new CustomWebApplicationFactory();
        const string userId = "normal-user-link-guard";
        await CreateIdentityUserAsync(factory, userId, "normal-user-link-guard@example.test", ApplicationRoles.User);
        var tenantId = await CreateTenantAsync(factory, "normal-link-guard");
        using var client = factory.CreateAuthenticatedClient(userId, ApplicationRoles.User);

        var response = await client.GetAsync($"/Tenant/LinkIdentity/{tenantId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<int> CreateTenantAsync(
        CustomWebApplicationFactory factory,
        string suffix,
        string? applicationUserId = null)
    {
        var tenantId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var tenant = TestDataBuilder.Tenant(suffix);
            tenant.ApplicationUserId = applicationUserId;
            context.Tenants.Add(tenant);
            await context.SaveChangesAsync();
            tenantId = tenant.Id;
        });
        return tenantId;
    }

    private static async Task<(int TenantId, string ProjectName, string UnitName, string ContractNumber)>
        CreateTenantWithContractAsync(
            CustomWebApplicationFactory factory,
            string suffix,
            string tenantEmail)
    {
        var result = (TenantId: 0, ProjectName: $"Project {suffix}", UnitName: $"Unit {suffix}", ContractNumber: $"CTR-{suffix}");
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var project = TestDataBuilder.Project(result.ProjectName);
            var tenant = TestDataBuilder.Tenant(suffix);
            tenant.Email = tenantEmail;
            var deposit = TestDataBuilder.Deposit();
            context.AddRange(project, tenant, deposit);
            await context.SaveChangesAsync();

            var unit = TestDataBuilder.Unit(project.Id, result.UnitName);
            context.Units.Add(unit);
            await context.SaveChangesAsync();

            var contract = TestDataBuilder.Contract(
                unit.Id,
                tenant.Id,
                deposit.Id,
                DateTime.UtcNow.Date.AddMonths(-1),
                DateTime.UtcNow.Date.AddYears(1));
            contract.TawtheeqNo = result.ContractNumber;
            context.Contracts.Add(contract);
            await context.SaveChangesAsync();
            result.TenantId = tenant.Id;
        });
        return result;
    }

    private static async Task CreateIdentityUserAsync(
        CustomWebApplicationFactory factory,
        string userId,
        string email,
        params string[] roles)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
        var user = TestDataBuilder.User(userId, email);
        var create = await userManager.CreateAsync(user);
        Assert.True(create.Succeeded, string.Join("; ", create.Errors.Select(error => error.Description)));
        foreach (var role in roles)
        {
            var addRole = await userManager.AddToRoleAsync(user, role);
            Assert.True(addRole.Succeeded, string.Join("; ", addRole.Errors.Select(error => error.Description)));
        }
    }

    private static async Task CreateIdentityUserWithPasswordAsync(
        CustomWebApplicationFactory factory,
        string userId,
        string email,
        string password,
        params string[] roles)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
        var user = TestDataBuilder.User(userId, email);
        var create = await userManager.CreateAsync(user, password);
        Assert.True(create.Succeeded, string.Join("; ", create.Errors.Select(error => error.Description)));
        foreach (var role in roles)
        {
            var addRole = await userManager.AddToRoleAsync(user, role);
            Assert.True(addRole.Succeeded, string.Join("; ", addRole.Errors.Select(error => error.Description)));
        }
    }

    private static async Task<HttpResponseMessage> PostLoginAsync(
        HttpClient client,
        string email,
        string password)
    {
        var token = await GetAntiforgeryTokenAsync(client, "/Account/Login");
        return await client.PostAsync("/Account/Login", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", token),
            new("Email", email),
            new("Password", password),
            new("RememberMe", "false")
        ]));
    }

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string route)
    {
        var html = await client.GetStringAsync(route);
        var match = Regex.Match(
            html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
            RegexOptions.IgnoreCase);
        Assert.True(match.Success, $"No anti-forgery token was rendered by {route}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private sealed class TestCurrentUser(string userId, params string[] roles) : ICurrentUser
    {
        public string UserId => userId;
        public string UserName => userId;
        public bool IsAuthenticated => true;
        public bool IsInRole(string role) => roles.Contains(role, StringComparer.Ordinal);
    }
}
