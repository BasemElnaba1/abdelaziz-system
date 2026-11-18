using System.Net;
using System.Text.RegularExpressions;
using HossamFullAuth.Data;
using HossamFullAuth.Models;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.Request;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Requests;

public sealed class TenantServiceRequestWorkflowTests
{
    [Theory]
    [InlineData(true, "Normal")]
    [InlineData(false, "Urgent")]
    [InlineData(false, "invalid")]
    public async Task PriorityComesFromService_IgnoresPostedPriority_AndKeepsHistory(bool urgent, string posted)
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "service-priority");
        await factory.WithDbContextAsync(async db => {
            (await db.TypeOfServices.FindAsync(scenario.ServiceTypeId))!.IsUrgent = urgent;
            await db.SaveChangesAsync();
        });
        using var tenant = factory.CreateAuthenticatedClient(scenario.UserId, ApplicationRoles.User);
        var html = await tenant.GetStringAsync("/MyRequests/Create");
        Assert.DoesNotContain("name=\"Priority\"", html);
        var token = await GetAntiforgeryTokenAsync(tenant, "/MyRequests/Create");
        var response = await tenant.PostAsync("/MyRequests/Create", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("ServiceTypeId", scenario.ServiceTypeId.ToString()),
            new("Description", "A repair is needed in the kitchen"), new("Priority", posted)]));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await factory.WithDbContextAsync(async db => {
            var request = await db.Requests.SingleAsync(r => r.CreatedByUser == scenario.UserId);
            Assert.Equal(urgent ? RequestPriority.Urgent : RequestPriority.Normal, request.Priority);
            (await db.TypeOfServices.FindAsync(scenario.ServiceTypeId))!.IsUrgent = !urgent;
            await db.SaveChangesAsync();
            await db.Entry(request).ReloadAsync();
            Assert.Equal(urgent ? RequestPriority.Urgent : RequestPriority.Normal, request.Priority);
        });
    }

    [Fact]
    public async Task StaffCanCreateAndEditUrgentService()
    {
        using var factory = new CustomWebApplicationFactory();
        await CreateIdentityUserAsync(factory, "service-editor", ApplicationRoles.Employee);
        using var employee = factory.CreateAuthenticatedClient("service-editor", ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(employee, "/TypeOfService/Create");
        var created = await employee.PostAsync("/TypeOfService/Create", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("Name", "Water Leak"), new("IsUrgent", "true")]));
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var id = 0;
        await factory.WithDbContextAsync(async db => {
            var service = await db.TypeOfServices.SingleAsync(s => s.Name == "Water Leak");
            id = service.Id; Assert.True(service.IsUrgent);
        });
        var edit = await employee.GetStringAsync($"/TypeOfService/Edit/{id}");
        Assert.Contains("name=\"IsUrgent\"", edit);
        var edited = await employee.PostAsync($"/TypeOfService/Edit/{id}", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("Id", id.ToString()), new("Name", "Water Leak"), new("IsUrgent", "false")]));
        Assert.Equal(HttpStatusCode.Redirect, edited.StatusCode);
        await factory.WithDbContextAsync(async db => Assert.False((await db.TypeOfServices.FindAsync(id))!.IsUrgent));
    }

    [Fact]
    public async Task EmailFailureDoesNotDelaySubmissionOrRemoveSavedPhotos()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "queued", withSupplier: true);
        await factory.WithDbContextAsync(async db => {
            var contract = await db.SupplierContracts.SingleAsync(c => c.SupplierId == scenario.SupplierId);
            contract.TypeOfServiceId = scenario.ServiceTypeId; await db.SaveChangesAsync();
        });
        var email = (FakeEmailService)factory.Services.GetRequiredService<HossamFullAuth.Services.Email.IEmailService>();
        email.Succeeds = false;
        using var tenant = factory.CreateAuthenticatedClient(scenario.UserId, ApplicationRoles.User);
        var token = await GetAntiforgeryTokenAsync(tenant, "/MyRequests/Create");
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(token), "__RequestVerificationToken");
        form.Add(new StringContent(scenario.ServiceTypeId.ToString()), "ServiceTypeId");
        form.Add(new StringContent("The kitchen tap needs repair"), "Description");
        form.Add(new ByteArrayContent([137,80,78,71,13,10,26,10]), "Photos", "tap.png");
        var response = await tenant.PostAsync("/MyRequests/Create", form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(email.Sent);
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<HossamFullAuth.Services.Email.MaintenanceNotificationProcessor>().ProcessAsync(default);
        Assert.Single(email.Sent);
        await factory.WithDbContextAsync(async db => {
            var request = await db.Requests.SingleAsync(r => r.CreatedByUser == scenario.UserId);
            Assert.Equal(StateOfRequest.SupplierAssigned, request.State);
            Assert.Equal(scenario.SupplierId, request.SupplierId);
            var key = Assert.Single(request.PhotoKeys);
            Assert.True(factory.Services.GetRequiredService<IFileStorageService>().Exists(key));
            var queued = await db.MaintenanceNotifications.SingleAsync(n => n.RequestId == request.Id);
            Assert.Equal(MaintenanceNotificationState.Pending, queued.State);
            Assert.Equal(1, queued.Attempts);
        });
    }

    [Fact]
    public async Task UrgentRouting_MessagesAndAuditRemainScoped()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "urgent", withSupplier: true);
        var other = await SeedScenarioAsync(factory, "urgent-other", withSupplier: true);
        await CreateIdentityUserAsync(factory, "urgent-staff", ApplicationRoles.Employee);
        await factory.WithDbContextAsync(async db => {
            var contract = await db.SupplierContracts.SingleAsync(c => c.SupplierId == scenario.SupplierId);
            contract.TypeOfServiceId = scenario.ServiceTypeId; contract.CoverageType = CoverageType.IncludedInContract;
            (await db.TypeOfServices.FindAsync(scenario.ServiceTypeId))!.IsUrgent = true;
            await db.SaveChangesAsync();
        });
        using var tenant = factory.CreateAuthenticatedClient(scenario.UserId, ApplicationRoles.User);
        var token = await GetAntiforgeryTokenAsync(tenant, "/MyRequests/Create");
        Assert.Equal(HttpStatusCode.Redirect, (await tenant.PostAsync("/MyRequests/Create", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("ServiceTypeId", scenario.ServiceTypeId.ToString()),
            new("Description", "Urgent water leak in the kitchen"), new("Priority", "Urgent")]))).StatusCode);
        int id = 0;
        await factory.WithDbContextAsync(async db => {
            var request = await db.Requests.SingleAsync(r => r.CreatedByUser == scenario.UserId);
            id = request.Id; Assert.Equal(RequestPriority.Urgent, request.Priority);
            Assert.Equal(scenario.SupplierId, request.SupplierId); Assert.NotNull(request.SupplierAssignedAt);
            Assert.Contains(await db.RequestEvents.Where(e => e.RequestId == id).ToListAsync(), e => e.Action == "Supplier auto-assigned");
        });
        using var supplier = factory.CreateAuthenticatedClient("supplier-urgent", ApplicationRoles.Supplier);
        using var stranger = factory.CreateAuthenticatedClient("supplier-urgent-other", ApplicationRoles.Supplier);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/SupplierPortal/Details/{id}")).StatusCode);
        var mail = (FakeEmailService)factory.Services.GetRequiredService<HossamFullAuth.Services.Email.IEmailService>();
        Assert.Empty(mail.Sent); // HTTP submission must never wait for or attempt delivery.
        await factory.WithDbContextAsync(async db => {
            var jobs = await db.MaintenanceNotifications.Where(n => n.RequestId == id).ToListAsync();
            Assert.Contains(jobs, n => n.Recipient == "urgent-staff@example.test");
            Assert.Contains(jobs, n => n.Recipient == "supplier-urgent@example.test");
            Assert.All(jobs, n => Assert.Equal(MaintenanceNotificationState.Pending, n.State));
        });
        using (var deliveryScope = factory.Services.CreateScope())
            await deliveryScope.ServiceProvider.GetRequiredService<HossamFullAuth.Services.Email.MaintenanceNotificationProcessor>().ProcessAsync(default);
        Assert.Contains(mail.Sent, m => m.Recipient == "urgent-staff@example.test" && m.Subject.Contains("Urgent"));
        Assert.Contains(mail.Sent, m => m.Recipient == "supplier-urgent@example.test" && m.Subject.Contains("Urgent"));
        Assert.DoesNotContain(mail.Sent, m => m.Recipient == "supplier-urgent-other@example.test");
        Assert.Contains("Urgent", await supplier.GetStringAsync($"/SupplierPortal/Details/{id}"));
        await factory.WithDbContextAsync(async db => Assert.NotNull((await db.Requests.FindAsync(id))!.SupplierViewedAt));
        using var staff = factory.CreateAuthenticatedClient("urgent-staff", ApplicationRoles.Employee);
        var staffToken = await GetAntiforgeryTokenAsync(staff, $"/ServiceRequestQueue/{id}");
        Assert.Equal(HttpStatusCode.Redirect, (await staff.PostAsync($"/RequestConversation/{id}/Message", new FormUrlEncodedContent([
            new("__RequestVerificationToken", staffToken), new("version", await Version(factory, id)),
            new("text", "Private supervisor note"), new("internalOnly", "true")]))).StatusCode);
        Assert.DoesNotContain("Private supervisor note", await tenant.GetStringAsync($"/MyRequests/{id}"));
        Assert.DoesNotContain("Private supervisor note", await supplier.GetStringAsync($"/SupplierPortal/Details/{id}"));
        Assert.DoesNotContain("Private supervisor note", await staff.GetStringAsync($"/ServiceRequestQueue/{id}"));
        var stale = await Version(factory, id);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await staff.PostAsync($"/RequestConversation/{id}/Priority", new FormUrlEncodedContent([
            new("__RequestVerificationToken", staffToken), new("version", stale), new("priority", "Normal")]))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await staff.PostAsync($"/RequestConversation/{id}/Priority", new FormUrlEncodedContent([
            new("__RequestVerificationToken", staffToken), new("version", stale), new("priority", "Urgent")]))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await tenant.PostAsync($"/RequestConversation/{id}/Priority", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("version", await Version(factory, id)), new("priority", "Urgent")]))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await tenant.PostAsync($"/RequestConversation/{id}/Message", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("version", await Version(factory, id)),
            new("text", "Forged internal note"), new("internalOnly", "true")]))).StatusCode);
        await factory.WithDbContextAsync(async db => {
            var entry = await db.RequestEvents.FirstAsync(e => e.RequestId == id);
            entry.Action = "Tampered";
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        });
    }

    [Fact]
    public async Task RetiredCostRejectionDoesNotPreventTenantApproval()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "reject-cost", withSupplier: true);
        var other = await SeedScenarioAsync(factory, "reject-cost-other");
        int id = 0;
        await factory.WithDbContextAsync(async db => {
            var request = TestDataBuilder.Request(scenario.ProjectId, scenario.UnitId, scenario.SupplierId!.Value, scenario.ServiceTypeId, 0);
            request.CreatedByUser = scenario.UserId;
            request.TenantId = await db.Tenants.Where(t => t.ApplicationUserId == scenario.UserId).Select(t => t.Id).SingleAsync();
            request.CoverageType = CoverageType.TenantPaid; request.State = StateOfRequest.AwaitingApproval;
            request.QuotationAmount = 100; request.QuotationDescription = "Replace tap";
            db.Requests.Add(request); await db.SaveChangesAsync(); id = request.Id;
        });
        using var tenant = factory.CreateAuthenticatedClient(scenario.UserId, ApplicationRoles.User);
        using var stranger = factory.CreateAuthenticatedClient(other.UserId, ApplicationRoles.User);
        var token = await GetAntiforgeryTokenAsync(tenant, $"/MyRequests/{id}");
        var strangerToken = await GetAntiforgeryTokenAsync(stranger, "/MyRequests/Create");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await stranger.PostAsync($"/RequestConversation/{id}/RejectCost", new FormUrlEncodedContent([
            new("__RequestVerificationToken", strangerToken), new("version", await Version(factory, id)), new("reason", "Not my request")]))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await tenant.PostAsync($"/RequestConversation/{id}/RejectCost", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("version", await Version(factory, id)), new("reason", "Cost is too high")]))).StatusCode);
        await AssertRequestStateAsync(factory, id, StateOfRequest.AwaitingApproval);
        Assert.Equal(HttpStatusCode.Redirect, (await tenant.PostAsync($"/MyRequests/{id}/ApproveCost", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("version", await Version(factory, id))]))).StatusCode);
        using var supplier = factory.CreateAuthenticatedClient("supplier-reject-cost", ApplicationRoles.Supplier);
        Assert.Contains("Approved", await supplier.GetStringAsync($"/SupplierPortal/Details/{id}"));
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("future")]
    [InlineData("closed")]
    [InlineData("unspecified-category")]
    [InlineData("other-unit")]
    [InlineData("deleted-supplier")]
    [InlineData("unapproved-supplier")]
    public async Task Routing_ExcludesIneligibleContracts(string exclusion)
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "excluded", withSupplier: true);
        await factory.WithDbContextAsync(async db =>
        {
            var contract = await db.SupplierContracts.SingleAsync(c => c.SupplierId == scenario.SupplierId);
            contract.TypeOfServiceId = scenario.ServiceTypeId;
            switch (exclusion)
            {
                case "expired": contract.EndDate = DateTime.Today.AddDays(-1); break;
                case "future": contract.StartDate = DateTime.Today.AddDays(1); break;
                case "closed": contract.IsClosed = true; break;
                case "unspecified-category": contract.TypeOfServiceId = null; break;
                case "other-unit": contract.UnitId = scenario.OtherUnitId; break;
                case "deleted-supplier": (await db.Suppliers.FindAsync(scenario.SupplierId))!.IsDeleted = true; break;
                case "unapproved-supplier": (await db.Users.FindAsync("supplier-excluded"))!.IsSupplierAccount = false; break;
            }
            await db.SaveChangesAsync();
            var request = new Request { ProjectId = scenario.ProjectId, UnitId = scenario.UnitId, TypeOfServiceId = scenario.ServiceTypeId };
            await new MaintenanceRoutingService(db).RouteAsync(request);
            Assert.Equal(StateOfRequest.Unassigned, request.State);
            Assert.Null(request.SupplierId); Assert.Null(request.AssignedSupplierContractId);
        });
    }

    [Fact]
    public async Task UnassignedRequest_ManualAssignmentAndPhotosAreScoped()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "manual", withSupplier: true);
        var other = await SeedScenarioAsync(factory, "other");
        await CreateIdentityUserAsync(factory, "manual-employee", ApplicationRoles.Employee);
        await factory.WithDbContextAsync(async db =>
        {
            var contract = await db.SupplierContracts.SingleAsync(c => c.SupplierId == scenario.SupplierId);
            contract.IsClosed = true; await db.SaveChangesAsync();
        });
        using var tenant = factory.CreateAuthenticatedClient(scenario.UserId, ApplicationRoles.User);
        var token = await GetAntiforgeryTokenAsync(tenant, "/MyRequests/Create");
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(token), "__RequestVerificationToken");
        form.Add(new StringContent(scenario.ServiceTypeId.ToString()), "ServiceTypeId");
        form.Add(new StringContent("The kitchen tap is leaking continuously."), "Description");
        form.Add(new ByteArrayContent([137,80,78,71,13,10,26,10]), "Photos", "one.png");
        form.Add(new ByteArrayContent([137,80,78,71,13,10,26,10]), "Photos", "two.png");
        Assert.Equal(HttpStatusCode.Redirect, (await tenant.PostAsync("/MyRequests/Create", form)).StatusCode);
        int id = 0;
        await factory.WithDbContextAsync(async db =>
        {
            var request = await db.Requests.SingleAsync(r => r.CreatedByUser == scenario.UserId);
            id = request.Id; Assert.Equal(StateOfRequest.Unassigned, request.State); Assert.Equal(2, request.PhotoKeys.Count);
        });
        using var employee = factory.CreateAuthenticatedClient("manual-employee", ApplicationRoles.Employee);
        using var supplier = factory.CreateAuthenticatedClient("supplier-manual", ApplicationRoles.Supplier);
        using var stranger = factory.CreateAuthenticatedClient(other.UserId, ApplicationRoles.User);
        Assert.Equal(HttpStatusCode.OK, (await tenant.GetAsync($"/MyRequests/{id}/Photo/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/MyRequests/{id}/Photo/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await supplier.GetAsync($"/SupplierPortal/Photo/{id}?index=1")).StatusCode);
        Assert.Contains("Unassigned maintenance", await employee.GetStringAsync("/ServiceRequestQueue"));
        token = await GetAntiforgeryTokenAsync(employee, $"/ServiceRequestQueue/{id}");
        Assert.NotEqual(HttpStatusCode.Redirect, (await employee.PostAsync($"/ServiceRequestQueue/{id}/AssignSupplier", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("RequestId", id.ToString()), new("Version", await Version(factory, id)),
            new("SupplierId", scenario.SupplierId.ToString()!)]))).StatusCode);
        await AssertRequestStateAsync(factory, id, StateOfRequest.Unassigned);
        Assert.Equal(HttpStatusCode.NotFound, (await supplier.GetAsync($"/SupplierPortal/Photo/{id}?index=1")).StatusCode);
        await factory.WithDbContextAsync(async db => Assert.Null((await db.Requests.FindAsync(id))!.AssignedSupplierContractId));
    }

    [Theory]
    [InlineData(CoverageType.IncludedInContract)]
    [InlineData(CoverageType.OwnerExtraCharge)]
    [InlineData(CoverageType.TenantPaid)]
    public async Task RoutedRequest_EnforcesSingleReviewCorrectApprovalAndCompletion(CoverageType coverage)
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "routing", withSupplier: true);
        await CreateIdentityUserAsync(factory, "routing-employee", ApplicationRoles.Employee);
        await factory.WithDbContextAsync(async db =>
        {
            var contract = await db.SupplierContracts.SingleAsync(c => c.SupplierId == scenario.SupplierId);
            contract.TypeOfServiceId = scenario.ServiceTypeId; contract.CoverageType = coverage;
            await db.SaveChangesAsync();
        });
        using var tenant = factory.CreateAuthenticatedClient(scenario.UserId, ApplicationRoles.User);
        var tenantToken = await GetAntiforgeryTokenAsync(tenant, "/MyRequests/Create");
        Assert.Equal(HttpStatusCode.Redirect, (await tenant.PostAsync("/MyRequests/Create", new FormUrlEncodedContent([
            new("__RequestVerificationToken", tenantToken), new("ServiceTypeId", scenario.ServiceTypeId.ToString()),
            new("Description", "The kitchen tap is leaking continuously.")]))).StatusCode);
        int id = 0;
        await factory.WithDbContextAsync(async db =>
        {
            var request = await db.Requests.SingleAsync(r => r.CreatedByUser == scenario.UserId);
            id = request.Id; Assert.Equal(scenario.SupplierId, request.SupplierId);
            Assert.NotNull(request.ContractId); Assert.NotNull(request.AssignedSupplierContractId);
            Assert.Equal(coverage, request.CoverageType); Assert.Equal(StateOfRequest.SupplierAssigned, request.State);
        });
        using var supplier = factory.CreateAuthenticatedClient("supplier-routing", ApplicationRoles.Supplier);
        using var employee = factory.CreateAuthenticatedClient("routing-employee", ApplicationRoles.Employee);
        var supplierToken = await GetAntiforgeryTokenAsync(supplier, $"/SupplierPortal/Details/{id}");
        var employeeToken = await GetAntiforgeryTokenAsync(employee, $"/ServiceRequestQueue/{id}");
        async Task<HttpResponseMessage> Post(HttpClient client, string url, string token, params KeyValuePair<string,string>[] extra) =>
            await client.PostAsync(url, new FormUrlEncodedContent(new[] { new KeyValuePair<string,string>("__RequestVerificationToken", token), new("Version", await Version(factory, id)) }.Concat(extra)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(supplier, $"/SupplierPortal/Start/{id}", supplierToken)).StatusCode);
        var goodId = 0;
        await factory.WithDbContextAsync(async db => {
            var request = await db.Requests.FindAsync(id);
            var good = new SupplierGood { SupplierId = request!.SupplierId!.Value, TypeOfServiceId = request.TypeOfServiceId, Name = "Review snapshot tap", EstimatedPrice = 12.50m };
            db.SupplierGoods.Add(good); await db.SaveChangesAsync(); goodId = good.Id;
        });
        Assert.Equal(HttpStatusCode.Redirect, (await Post(supplier, $"/SupplierPortal/Quote/{id}", supplierToken, new("amount", "125"), new("description", "Replace the tap"), new("coverage", coverage.ToString()),
            new("goods[0].GoodId", goodId.ToString()), new("goods[0].Selected", "true"), new("goods[0].Quantity", "2"))).StatusCode);
        await factory.WithDbContextAsync(async db => {
            var good = await db.SupplierGoods.FindAsync(goodId);
            good!.Name = "Renamed catalog tap"; good.EstimatedPrice = 99; good.IsActive = false;
            await db.SaveChangesAsync();
            var snapshot = await db.RequestGoods.SingleAsync(g => g.RequestId == id);
            Assert.Equal("Review snapshot tap", snapshot.Name); Assert.Equal(12.50m, snapshot.EstimatedPrice); Assert.Equal(2, snapshot.Quantity);
            snapshot.Quantity = 3;
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        });
        var tenantDetails = await tenant.GetStringAsync($"/MyRequests/{id}");
        if (coverage == CoverageType.OwnerExtraCharge)
        {
            Assert.DoesNotContain("Estimated repair cost", tenantDetails);
            Assert.DoesNotContain("125.00", tenantDetails);
            Assert.DoesNotContain("Replace the tap", tenantDetails);
        }
        else
        {
            Assert.Contains("Estimated repair cost", tenantDetails);
            Assert.Contains("125.00", tenantDetails);
        }
        var goodsQueue = await employee.GetStringAsync("/ServiceRequestQueue?q=Review%20snapshot%20tap&goods=tap");
        Assert.Contains($"Request #{id}", goodsQueue);
        Assert.Contains("Goods quantity summary by supplier", goodsQueue);
        Assert.Contains("Review snapshot tap", goodsQueue);
        Assert.DoesNotContain("Renamed catalog tap", goodsQueue);
        Assert.Contains("No matching requests", await employee.GetStringAsync("/ServiceRequestQueue?goods=nonexistent-part"));
        var export = await employee.GetAsync("/ServiceRequestQueue/ExportExcel?goods=tap");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        foreach (var page in new[] { await supplier.GetStringAsync($"/SupplierPortal/Details/{id}"), await tenant.GetStringAsync($"/MyRequests/{id}"), await employee.GetStringAsync($"/ServiceRequestQueue/{id}") })
        {
            Assert.Contains("Review snapshot tap", page); Assert.DoesNotContain("Estimated unit price", page); Assert.DoesNotContain("Renamed catalog tap", page);
        }

        if (coverage != CoverageType.IncludedInContract)
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(supplier, $"/SupplierPortal/Start/{id}", supplierToken)).StatusCode);

            await AssertRequestStateAsync(factory, id, StateOfRequest.AwaitingApproval);
            var approvalLabel = coverage == CoverageType.TenantPaid ? "Waiting for Tenant Approval" : "Waiting for Employee Approval";
            Assert.Contains(approvalLabel, await supplier.GetStringAsync($"/SupplierPortal/Details/{id}"));
            Assert.Contains(approvalLabel, await tenant.GetStringAsync($"/MyRequests/{id}"));
            Assert.Contains(approvalLabel, await employee.GetStringAsync($"/ServiceRequestQueue/{id}"));
            var staleVersion = await Version(factory, id);
            var wrong = coverage == CoverageType.TenantPaid
                ? await Post(employee, $"/ServiceRequestQueue/{id}/ApproveCost", employeeToken)
                : await Post(tenant, $"/MyRequests/{id}/ApproveCost", tenantToken);
            Assert.NotEqual(HttpStatusCode.Redirect, wrong.StatusCode);
            var approved = coverage == CoverageType.TenantPaid
                ? await Post(tenant, $"/MyRequests/{id}/ApproveCost", tenantToken)
                : await Post(employee, $"/ServiceRequestQueue/{id}/ApproveCost", employeeToken);
            Assert.Equal(HttpStatusCode.Redirect, approved.StatusCode);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await supplier.PostAsync($"/SupplierPortal/Start/{id}", new FormUrlEncodedContent([
                new("__RequestVerificationToken", supplierToken), new("Version", staleVersion)]))).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Redirect, (await Post(supplier, $"/SupplierPortal/Start/{id}", supplierToken)).StatusCode);
        await AssertRequestStateAsync(factory, id, StateOfRequest.inprogress);
        using var evidence = new MultipartFormDataContent();
        evidence.Add(new StringContent(supplierToken), "__RequestVerificationToken");
        evidence.Add(new StringContent(await Version(factory, id)), "Version");
        evidence.Add(new StringContent("Replaced the tap"), "ActionsTaken");
        evidence.Add(new StringContent("true"), "Complete");
        evidence.Add(new ByteArrayContent([137,80,78,71,13,10,26,10]), "Photo", "work.png");
        Assert.Equal(HttpStatusCode.Redirect, (await supplier.PostAsync($"/SupplierPortal/Update/{id}", evidence)).StatusCode);
        await factory.WithDbContextAsync(async db =>
        {
            var expenses = await db.Expenses.Where(e => e.RequestId == id).ToListAsync();
            if (coverage == CoverageType.OwnerExtraCharge)
            {
                var expense = Assert.Single(expenses);
                Assert.Equal(125m, expense.Amount);
                Assert.False(expense.IsDone);
                Assert.Null(expense.BankAccountsId);
                Assert.False(await db.BankAccountTransactions.AnyAsync(t => t.ExpenseId == expense.Id));
            }
            else Assert.Empty(expenses);
        });
        if (coverage == CoverageType.OwnerExtraCharge)
            Assert.Contains("/Expenses/Details/", await employee.GetStringAsync("/Expenses?Search=Replace%20the%20tap"));
        async Task<HttpResponseMessage> RecordExpense(decimal amount) => await employee.PostAsync($"/Expenses/FromRequest/{id}", new FormUrlEncodedContent([
            new("__RequestVerificationToken", employeeToken), new("Form.Version", await Version(factory, id)),
            new("Form.Amount", amount.ToString(System.Globalization.CultureInfo.InvariantCulture)), new("Form.Date", DateTime.Today.ToString("yyyy-MM-dd")), new("Form.Description", "Approved repair") ]));
        Assert.Equal(HttpStatusCode.OK, (await RecordExpense(999)).StatusCode);
        var expenseResponse = await RecordExpense(125);
        Assert.Equal(HttpStatusCode.OK, expenseResponse.StatusCode);
        await factory.WithDbContextAsync(async db => Assert.Equal(coverage == CoverageType.OwnerExtraCharge ? 1 : 0, await db.Expenses.CountAsync(e => e.RequestId == id)));
        var completedState = StateOfRequest.completed;
        await factory.WithDbContextAsync(async db => Assert.Null((await db.Requests.FindAsync(id))!.PendingVerificationAt));
        await AssertRequestStateAsync(factory, id, completedState);
        Assert.NotEqual(HttpStatusCode.Redirect, (await Post(employee, $"/ServiceRequestQueue/{id}/AssignSupplier", employeeToken, new("RequestId", id.ToString()), new("SupplierId", scenario.SupplierId.ToString()!))).StatusCode);
        await AssertRequestStateAsync(factory, id, completedState);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(employee, $"/RequestConversation/{id}/Reopen", employeeToken, new KeyValuePair<string,string>("reason", "Repair needs further attention"))).StatusCode);
        await AssertRequestStateAsync(factory, id, StateOfRequest.completed);
        var tracking = await employee.GetStringAsync($"/ServiceRequestQueue/{id}");
        foreach (var label in new[] { "Submitted", "Supplier Review", "Waiting Approval", "Approved", "In Progress", "Completed", "Estimated repair cost" }) Assert.Contains(label, tracking);
        foreach (var retired in new[] { "Save supervision changes", "Assign Supplier", "Confirm Completion", "Return to Supplier", "Reopen request" }) Assert.DoesNotContain(retired, tracking);
        foreach (var html in new[] { tracking, await tenant.GetStringAsync($"/MyRequests/{id}"), await supplier.GetStringAsync($"/SupplierPortal/Details/{id}") })
        {
            var visible = WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(html, "<script[\\s\\S]*?</script>", ""), "<[^>]+>", " "));
            foreach (var technical in new[] { "Request history", "Request History", "SupplierAssigned", "AwaitingApproval", "OwnerExtraCharge", "TenantPaid", "Supplier auto-assigned", "Payment responsibility selected", "Technical Metadata" })
                Assert.DoesNotContain(technical, visible);
            Assert.DoesNotMatch(@"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b", visible);
            Assert.DoesNotMatch(@"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}.*?Z", visible);
        }


    }

    [Fact]
    public async Task TenantCreatesUnassignedRequest_ForServerResolvedActiveUnit()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "tenant-create");
        using var client = factory.CreateAuthenticatedClient(scenario.UserId, ApplicationRoles.User);
        var token = await GetAntiforgeryTokenAsync(client, "/MyRequests/Create");
        using var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent(scenario.ServiceTypeId.ToString()), "ServiceTypeId" },
            { new StringContent("The kitchen tap is leaking continuously."), "Description" },
            // This value is deliberately ignored because the input model has no UnitId.
            { new StringContent(scenario.OtherUnitId.ToString()), "UnitId" }
        };

        var response = await client.PostAsync("/MyRequests/Create", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await factory.WithDbContextAsync(async context =>
        {
            var request = await context.Requests.SingleAsync(item => item.CreatedByUser == scenario.UserId);
            Assert.Equal(StateOfRequest.Unassigned, request.State);
            Assert.Null(request.SupplierId);
            Assert.Equal(scenario.UnitId, request.UnitId);
            Assert.NotEqual(scenario.OtherUnitId, request.UnitId);
            Assert.Equal(scenario.ProjectId, request.ProjectId);
            Assert.Equal(await context.Tenants.Where(t => t.ApplicationUserId == scenario.UserId).Select(t => t.Id).SingleAsync(), request.TenantId);
            Assert.Equal(scenario.ServiceTypeId, request.TypeOfServiceId);
            Assert.Equal(0m, request.Amount);
            Assert.Equal(0, request.NOOfPayment);
            Assert.Null(request.CompletedDate);
        });
    }

    [Fact]
    public async Task ApprovedTenant_CanOpenRequestIndexAfterLogin()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "request-index");
        var id = await CreateSubmittedRequestAsync(factory, scenario);
        var other = await SeedScenarioAsync(factory, "other-index");
        await CreateSubmittedRequestAsync(factory, other);
        using var client = factory.CreateAuthenticatedClient(scenario.UserId, ApplicationRoles.User);

        var response = await client.GetAsync("/MyRequests");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The kitchen tap is leaking continuously.", body);
        Assert.Contains($"Request #{id}", body);
        Assert.Contains($"/MyRequests/{id}", body);
        Assert.Contains("View Details", body);
        Assert.Contains("Summary of all your requests", body);
        Assert.DoesNotContain("Req-", body);
        var filtered = await client.GetStringAsync("/MyRequests?q=no-matching-request");
        Assert.Contains("No matching requests", filtered);
        // Summary remains tenant-scoped and unfiltered when the list has no matches.
        Assert.Matches("Active</h2><p[^>]*>1</p>", filtered);

    }

    [Fact]
    public async Task TenantAttachment_UsesPrivateStorageAndIsScopedToSubmittingUser()
    {
        using var factory = new CustomWebApplicationFactory();
        var first = await SeedScenarioAsync(factory, "attachment-a");
        var second = await SeedScenarioAsync(factory, "attachment-b");
        using var firstClient = factory.CreateAuthenticatedClient(first.UserId, ApplicationRoles.User);
        var token = await GetAntiforgeryTokenAsync(firstClient, "/MyRequests/Create");
        using var file = new ByteArrayContent([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 1, 2, 3]);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent(first.ServiceTypeId.ToString()), "ServiceTypeId" },
            { new StringContent("Water is entering near the window frame."), "Description" },
            { file, "Attachment", "window.png" }
        };
        Assert.Equal(HttpStatusCode.Redirect, (await firstClient.PostAsync("/MyRequests/Create", form)).StatusCode);

        var requestId = 0;
        string? storageKey = null;
        await factory.WithDbContextAsync(async context =>
        {
            var request = await context.Requests.SingleAsync(item => item.CreatedByUser == first.UserId);
            requestId = request.Id;
            storageKey = request.AttachmentKey;
        });
        Assert.NotNull(storageKey);
        Assert.StartsWith("service-requests/", storageKey, StringComparison.Ordinal);
        Assert.True(factory.Services.GetRequiredService<IFileStorageService>().Exists(storageKey!));

        Assert.Equal(HttpStatusCode.OK,
            (await firstClient.GetAsync($"/MyRequests/{requestId}/Attachment")).StatusCode);
        using var secondClient = factory.CreateAuthenticatedClient(second.UserId, ApplicationRoles.User);
        Assert.Equal(HttpStatusCode.NotFound,
            (await secondClient.GetAsync($"/MyRequests/{requestId}/Attachment")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await secondClient.GetAsync($"/MyRequests/{requestId}")).StatusCode);
    }

    [Fact]
    public async Task UnlinkedUser_CannotOpenOrCreateTenantRequests()
    {
        using var factory = new CustomWebApplicationFactory();
        const string userId = "unlinked-request-user";
        await CreateIdentityUserAsync(factory, userId, ApplicationRoles.User);
        using var client = factory.CreateAuthenticatedClient(userId, ApplicationRoles.User);

        var response = await client.GetAsync("/MyRequests");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("not linked to a tenant profile", await response.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EmployeeRequestApproval_IsRetiredWithoutCreatingExpenses()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "retired-Approve", withSupplier: true);
        await CreateIdentityUserAsync(factory, "retired-employee", ApplicationRoles.Employee);
        var id = await CreateSubmittedRequestAsync(factory, scenario);
        using var employee = factory.CreateAuthenticatedClient("retired-employee", ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(employee, $"/ServiceRequestQueue/{id}");
        var response = await employee.PostAsync($"/ServiceRequestQueue/{id}/Approve", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("RequestId", id.ToString()), new("Version", await Version(factory, id)),
            new("RejectionReason", "Old decision"), new("SupplierId", scenario.SupplierId.ToString()!)]));
        Assert.NotEqual(HttpStatusCode.Redirect, response.StatusCode);
        await AssertRequestStateAsync(factory, id, StateOfRequest.Submitted);
        await factory.WithDbContextAsync(async db => Assert.Empty(await db.Expenses.Where(e => e.RequestId == id).ToListAsync()));
    }

    [Fact]
    public async Task NormalUser_CannotUseEmployeeApprovalEndpoint()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "no-self-approval", withSupplier: true);
        var requestId = await CreateSubmittedRequestAsync(factory, scenario);
        using var user = factory.CreateAuthenticatedClient(scenario.UserId, ApplicationRoles.User);

        var response = await user.PostAsync($"/ServiceRequestQueue/{requestId}/BeginReview",
            new FormUrlEncodedContent([
                new("RequestId", requestId.ToString()),
                    new("Version", await Version(factory, requestId))
            ]));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await factory.WithDbContextAsync(async context =>
        {
            var request = await context.Requests.AsNoTracking().SingleAsync(item => item.Id == requestId);
            Assert.Null(request.SupplierId);
            Assert.Equal(StateOfRequest.Submitted, request.State);
        });
    }

    [Fact]
    public async Task Admin_CanOpenEmployeeRequestQueue()
    {
        using var factory = new CustomWebApplicationFactory();
        const string adminId = "request-queue-admin";
        await CreateIdentityUserAsync(factory, adminId, ApplicationRoles.Admin);
        using var admin = factory.CreateAuthenticatedClient(adminId, ApplicationRoles.Admin);

        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/ServiceRequestQueue")).StatusCode);
    }

    [Fact]
    public async Task EmployeeDecision_RequiresAntiforgeryToken()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "decision-antiforgery");
        var requestId = await CreateSubmittedRequestAsync(factory, scenario);
        const string employeeId = "decision-antiforgery-employee";
        await CreateIdentityUserAsync(factory, employeeId, ApplicationRoles.Employee);
        using var employee = factory.CreateAuthenticatedClient(employeeId, ApplicationRoles.Employee);

        var response = await employee.PostAsync($"/ServiceRequestQueue/{requestId}/BeginReview",
            new FormUrlEncodedContent([new("RequestId", requestId.ToString()),
                    new("Version", await Version(factory, requestId))]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await factory.WithDbContextAsync(async context =>
            Assert.Equal(StateOfRequest.Submitted,
                await context.Requests.Where(item => item.Id == requestId).Select(item => item.State).SingleAsync()));
    }

    [Fact]
    public async Task ReviewService_RejectsRequestCreatedByCurrentReviewer()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "reviewer-guard", withSupplier: true);
        const string employeeId = "employee-own-request";
        await CreateIdentityUserAsync(factory, employeeId, ApplicationRoles.Employee);
        var requestId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            var request = TestDataBuilder.Request(
                scenario.ProjectId, scenario.UnitId, scenario.SupplierId!.Value, scenario.ServiceTypeId, 0);
            request.SupplierId = null;
            request.State = StateOfRequest.Submitted;
            request.CreatedByUser = employeeId;
            request.UpdatedByUser = employeeId;
            context.Requests.Add(request);
            await context.SaveChangesAsync();
            requestId = request.Id;
        });
        using var client = factory.CreateAuthenticatedClient(employeeId, ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(client, $"/ServiceRequestQueue/{requestId}");

        var response = await client.PostAsync($"/ServiceRequestQueue/{requestId}/BeginReview",
            new FormUrlEncodedContent([
                new("__RequestVerificationToken", token),
                new("RequestId", requestId.ToString()),
                    new("Version", await Version(factory, requestId))
            ]));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("operation has been retired", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EmployeeRequestRejection_IsRetired()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "retired-Reject", withSupplier: true);
        await CreateIdentityUserAsync(factory, "retired-employee", ApplicationRoles.Employee);
        var id = await CreateSubmittedRequestAsync(factory, scenario);
        using var employee = factory.CreateAuthenticatedClient("retired-employee", ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(employee, $"/ServiceRequestQueue/{id}");
        var response = await employee.PostAsync($"/ServiceRequestQueue/{id}/Reject", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("RequestId", id.ToString()), new("Version", await Version(factory, id)),
            new("RejectionReason", "Old decision"), new("SupplierId", scenario.SupplierId.ToString()!)]));
        Assert.NotEqual(HttpStatusCode.Redirect, response.StatusCode);
        await AssertRequestStateAsync(factory, id, StateOfRequest.Submitted);
        await factory.WithDbContextAsync(async db => Assert.Empty(await db.Expenses.Where(e => e.RequestId == id).ToListAsync()));
    }

    [Fact]
    public async Task EmployeeAssignment_IsRetired()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedScenarioAsync(factory, "retired-AssignSupplier", withSupplier: true);
        await CreateIdentityUserAsync(factory, "retired-employee", ApplicationRoles.Employee);
        var id = await CreateSubmittedRequestAsync(factory, scenario);
        using var employee = factory.CreateAuthenticatedClient("retired-employee", ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(employee, $"/ServiceRequestQueue/{id}");
        var response = await employee.PostAsync($"/ServiceRequestQueue/{id}/AssignSupplier", new FormUrlEncodedContent([
            new("__RequestVerificationToken", token), new("RequestId", id.ToString()), new("Version", await Version(factory, id)),
            new("RejectionReason", "Old decision"), new("SupplierId", scenario.SupplierId.ToString()!)]));
        Assert.NotEqual(HttpStatusCode.Redirect, response.StatusCode);
        await AssertRequestStateAsync(factory, id, StateOfRequest.Submitted);
        await factory.WithDbContextAsync(async db => Assert.Empty(await db.Expenses.Where(e => e.RequestId == id).ToListAsync()));
    }

    private static async Task<string> Version(CustomWebApplicationFactory factory, int id)
    {
        var version = Guid.Empty;
        await factory.WithDbContextAsync(async db => version = await db.Requests.Where(r => r.Id == id).Select(r => r.Version).SingleAsync());
        return version.ToString();
    }

    private static async Task<int> CreateSubmittedRequestAsync(
        CustomWebApplicationFactory factory,
        Scenario scenario)
    {
        // Historical fixture used to verify that retired employee actions cannot advance old requests.
        var requestId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            var request = TestDataBuilder.Audit(new Request { Type = "unit", Description = "The kitchen tap is leaking continuously.",
                Date = DateTime.Now, UnitId = scenario.UnitId, ProjectId = scenario.ProjectId, TypeOfServiceId = scenario.ServiceTypeId,
                State = StateOfRequest.Submitted });
            request.CreatedByUser = scenario.UserId;
            context.Requests.Add(request);
            await context.SaveChangesAsync();
            requestId = request.Id;
        });
        return requestId;
    }

    private static Task AssertRequestStateAsync(
        CustomWebApplicationFactory factory,
        int requestId,
        StateOfRequest expectedState) =>
        factory.WithDbContextAsync(async context =>
            Assert.Equal(expectedState,
                await context.Requests.AsNoTracking()
                    .Where(item => item.Id == requestId)
                    .Select(item => item.State)
                    .SingleAsync()));

    private static async Task<Scenario> SeedScenarioAsync(
        CustomWebApplicationFactory factory,
        string suffix,
        bool withSupplier = false)
    {
        var userId = $"portal-{suffix}";
        await CreateIdentityUserAsync(factory, userId, ApplicationRoles.User);
        if (withSupplier) await CreateIdentityUserAsync(factory, "supplier-" + suffix, ApplicationRoles.Supplier);
        var result = new Scenario(userId);
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var project = TestDataBuilder.Project($"Project {suffix}");
            context.Projects.Add(project);
            await context.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id, $"Unit {suffix}");
            var otherUnit = TestDataBuilder.Unit(project.Id, $"Other {suffix}");
            var tenant = TestDataBuilder.Tenant(suffix);
            tenant.ApplicationUserId = userId;
            var serviceType = TestDataBuilder.ServiceType();
            serviceType.Name = $"Plumbing {suffix}";
            var deposit = TestDataBuilder.Deposit();
            context.AddRange(unit, otherUnit, tenant, serviceType, deposit);
            await context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(
                unit.Id, tenant.Id, deposit.Id, DateTime.Today.AddMonths(-1), DateTime.Today.AddMonths(11));
            context.Contracts.Add(contract);

            Supplier? supplier = null;
            if (withSupplier)
            {
                supplier = TestDataBuilder.Supplier();
                supplier.Name = $"Supplier {suffix}";
                supplier.Email = $"supplier-{suffix}@example.test";
                supplier.ApplicationUserId = "supplier-" + suffix;
                context.Suppliers.Add(supplier);
            }
            await context.SaveChangesAsync();
            if (supplier != null)
            {
                context.SupplierContracts.Add(TestDataBuilder.Audit(new SupplierContract { SupplierId = supplier.Id, ProjectId = project.Id,
                    StartDate = DateTime.Today.AddDays(-1), EndDate = DateTime.Today.AddDays(1), CopyAtt = "" }));
                context.SupplierServices.Add(TestDataBuilder.Audit(new SupplierServices
                {
                    SupplierId = supplier.Id,
                    TypeOfServiceId = serviceType.Id
                }));
                await context.SaveChangesAsync();
            }

            result = new Scenario(userId, project.Id, unit.Id, otherUnit.Id, serviceType.Id, supplier?.Id);
        });
        return result;
    }

    private static async Task CreateIdentityUserAsync(
        CustomWebApplicationFactory factory,
        string userId,
        string role)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
        var user = TestDataBuilder.User(userId, $"{userId}@example.test");
        user.IsSupplierAccount = role == ApplicationRoles.Supplier;
        var created = await userManager.CreateAsync(user);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(item => item.Description)));
        var roleResult = await userManager.AddToRoleAsync(user, role);
        Assert.True(roleResult.Succeeded, string.Join("; ", roleResult.Errors.Select(item => item.Description)));
    }

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string route)
    {
        var html = await client.GetStringAsync(route);
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
            RegexOptions.IgnoreCase);
        Assert.True(match.Success, $"No anti-forgery token was rendered by {route}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private sealed record Scenario(
        string UserId,
        int ProjectId = 0,
        int UnitId = 0,
        int OtherUnitId = 0,
        int ServiceTypeId = 0,
        int? SupplierId = null);
}
