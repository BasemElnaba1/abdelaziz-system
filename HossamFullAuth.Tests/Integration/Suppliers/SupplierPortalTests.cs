using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using HossamFullAuth.Models;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Suppliers;

public sealed class SupplierPortalTests
{
    [Fact]
    public async Task GoodsAreSupplierScoped_AndReviewRejectsInvalidSelections()
    {
        using var factory = new CustomWebApplicationFactory();
        var first = await Seed(factory, "goods-owner");
        var second = await Seed(factory, "goods-other");
        var ownId = 0; var otherId = 0; var inactiveId = 0; var wrongServiceId = 0;
        await factory.WithDbContextAsync(async db => {
            var request = await db.Requests.FindAsync(first.Job);
            var wrongService = TestDataBuilder.ServiceType(); db.Add(wrongService); await db.SaveChangesAsync();
            var own = new SupplierGood { SupplierId = first.Supplier, TypeOfServiceId = request!.TypeOfServiceId, Name = "Own pipe", EstimatedPrice = 10 };
            var other = new SupplierGood { SupplierId = second.Supplier, TypeOfServiceId = request.TypeOfServiceId, Name = "Other pipe", EstimatedPrice = 10 };
            var inactive = new SupplierGood { SupplierId = first.Supplier, TypeOfServiceId = request.TypeOfServiceId, Name = "Inactive pipe", IsActive = false };
            var wrong = new SupplierGood { SupplierId = first.Supplier, TypeOfServiceId = wrongService.Id, Name = "Wrong service pipe" };
            db.AddRange(own, other, inactive, wrong); await db.SaveChangesAsync();
            ownId = own.Id; otherId = other.Id; inactiveId = inactive.Id; wrongServiceId = wrong.Id;
        });
        using var client = factory.CreateAuthenticatedClient("goods-owner", ApplicationRoles.Supplier);
        var details = await client.GetStringAsync($"/SupplierPortal/Details/{first.Job}");
        Assert.Contains("Own pipe", details);
        foreach (var hidden in new[] { "Other pipe", "Inactive pipe", "Wrong service pipe" }) Assert.DoesNotContain(hidden, details);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/SupplierPortal/Goods/{otherId}")).StatusCode);
        var token = ExtractToken(details);
        foreach (var selection in new[] { (otherId, "1"), (inactiveId, "1"), (wrongServiceId, "1"), (ownId, "0"), (ownId, "10001") })
        {
            var response = await client.PostAsync($"/SupplierPortal/Quote/{first.Job}", Form(token,
                ("version", await Version(factory, first.Job)), ("amount", "20"), ("description", "Repair pipe"), ("coverage", "TenantPaid"),
                ("goods[0].GoodId", selection.Item1.ToString()), ("goods[0].Selected", "true"), ("goods[0].Quantity", selection.Item2)));
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        }
        var tampered = await client.PostAsync("/SupplierPortal/SaveGood", Form(token, ("Id", otherId.ToString()), ("Name", "Stolen"), ("EstimatedPrice", "1")));
        Assert.Equal(HttpStatusCode.NotFound, tampered.StatusCode);
        await factory.WithDbContextAsync(async db => {
            Assert.Empty(await db.RequestGoods.ToListAsync());
            Assert.Null((await db.Requests.FindAsync(first.Job))!.QuotationAmount);
            Assert.Equal("Other pipe", (await db.SupplierGoods.FindAsync(otherId))!.Name);
        });
        var create = await client.PostAsync("/SupplierPortal/SaveGood", Form(token, ("requestId", first.Job.ToString()), ("Name", "Quick valve")));
        Assert.Equal(HttpStatusCode.Redirect, create.StatusCode);
        Assert.Contains("Quick valve", await client.GetStringAsync($"/SupplierPortal/Details/{first.Job}"));
        var catalog = await client.GetStringAsync("/SupplierPortal/Goods");
        Assert.DoesNotContain("Other pipe", catalog);
        Assert.DoesNotContain("name=\"EstimatedPrice\"", catalog);
        await factory.WithDbContextAsync(async db =>
            Assert.Equal(0m, (await db.SupplierGoods.SingleAsync(g => g.Name == "Quick valve")).EstimatedPrice));
    }

    [Fact]
    public async Task Registration_PendingNotification_Approval_Login_Revocation()
    {
        using var factory = new CustomWebApplicationFactory();
        using var anonymous = factory.CreateUnauthenticatedClient();
        var registrationHtml = await anonymous.GetStringAsync("/Account/Register");
        var registrationForm = Regex.Match(registrationHtml, "<form[^>]*>[\\s\\S]*?</form>").Value;
        Assert.Contains("name=\"IsSupplierAccount\"", registrationForm);
        var token = ExtractToken(registrationHtml);
        var registered = await anonymous.PostAsync("/Account/Register", Form(token,
            ("FullName", "New Contractor"), ("Email", "new-contractor@example.test"),
            ("Password", "PortalPass123!"), ("ConfirmPassword", "PortalPass123!"), ("IsSupplierAccount", "true")));
        Assert.Equal(HttpStatusCode.Redirect, registered.StatusCode);
        string id = "";
        int supplierId = 0;
        await factory.WithDbContextAsync(async db =>
        {
            await TestDataBuilder.SeedAuditUserAsync(db);
            id = (await db.Users.SingleAsync(u => u.Email == "new-contractor@example.test")).Id;
            var supplier = TestDataBuilder.Supplier(); db.Suppliers.Add(supplier); await db.SaveChangesAsync(); supplierId = supplier.Id;
        });
        using var supplierClient = factory.CreateAuthenticatedClient(id, ApplicationRoles.Supplier);
        Assert.Equal(HttpStatusCode.Forbidden, (await supplierClient.GetAsync("/SupplierPortal")).StatusCode);
        var loginToken = await Token(anonymous, "/Account/Login");
        var deniedLogin = await anonymous.PostAsync("/Account/Login", Form(loginToken, ("Email", "new-contractor@example.test"), ("Password", "PortalPass123!")));
        Assert.Contains("pending approval", await deniedLogin.Content.ReadAsStringAsync());
        await Identity(factory, "review-employee", false, ApplicationRoles.Employee);
        using var employee = factory.CreateAuthenticatedClient("review-employee", ApplicationRoles.Employee);
        Assert.Contains("Supplier account approvals: 1 pending", await employee.GetStringAsync("/Home/Privacy"));
        var reviewHtml = await employee.GetStringAsync("/SupplierAccess");
        Assert.Contains("new-contractor@example.test", reviewHtml);
        Assert.DoesNotContain("new-contractor@example.test", await employee.GetStringAsync("/Tenant/PortalAccess"));
        var approve = await employee.PostAsync("/SupplierAccess/Approve", Form(ExtractToken(reviewHtml), ("applicationUserId", id), ("supplierId", supplierId.ToString())));
        Assert.Equal(HttpStatusCode.Redirect, approve.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await supplierClient.GetAsync("/SupplierPortal")).StatusCode);
        var login = await anonymous.PostAsync("/Account/Login", Form(loginToken, ("Email", "new-contractor@example.test"), ("Password", "PortalPass123!")));
        Assert.Equal("/SupplierPortal", login.Headers.Location?.OriginalString);
        var reject = await employee.PostAsync("/SupplierAccess/Reject", Form(await Token(employee, "/SupplierAccess"), ("applicationUserId", id)));
        Assert.Equal(HttpStatusCode.Redirect, reject.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await supplierClient.GetAsync("/SupplierPortal")).StatusCode);
        await factory.WithDbContextAsync(async db => Assert.Null((await db.Suppliers.FindAsync(supplierId))!.ApplicationUserId));
    }

    [Fact]
    public async Task OwnRecordsOnly_IncludingGuessedJobsAndImages_AndStaffEndpoints()
    {
        using var factory = new CustomWebApplicationFactory();
        var first = await Seed(factory, "one");
        var second = await Seed(factory, "two");
        using var client = factory.CreateAuthenticatedClient("one", ApplicationRoles.Supplier);
        var dashboard = await client.GetStringAsync("/SupplierPortal");
        Assert.Contains("Building one", dashboard);
        Assert.DoesNotContain("Building two", dashboard);
        Assert.DoesNotContain("Complaint two", dashboard);
        Assert.Contains("123.00", dashboard);
        foreach (var path in new[] { $"/SupplierPortal/Details/{second.Job}", $"/SupplierPortal/Attachment/{second.Job}", $"/SupplierPortal/Attachment/{first.Job}?entryId={second.Entry}&invoice=true" })
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        foreach (var path in new[] { "/Supplier", "/SupplierContract", "/Project", "/Expenses", "/ServiceRequestQueue", "/TenantPortal", "/SupplierAccess", "/attachments/payments/1/cheque-copy" })
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Installment/GetAll")).StatusCode);
        var response = await client.PostAsync($"/SupplierPortal/Update/{second.Job}", Form(await Token(client, $"/SupplierPortal/Details/{first.Job}"), ("ActionsTaken", "Unauthorized change"), ("Cost", "12")));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/SupplierPortal/Attachment/{first.Job}")).StatusCode);
    }

    [Fact]
    public async Task WorkHistory_ImagesAndCostsSurviveCompletion_CompletedJobIsImmutable()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await Seed(factory, "worker");
        using var client = factory.CreateAuthenticatedClient("worker", ApplicationRoles.Supplier);
        var path = $"/SupplierPortal/Details/{seeded.Job}";
        var token = await Token(client, path);
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync($"/SupplierPortal/Quote/{seeded.Job}", Form(token,
            ("Version", await Version(factory, seeded.Job)), ("amount", "25.50"), ("description", "Repair pipe"), ("coverage", "IncludedInContract")))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync($"/SupplierPortal/Start/{seeded.Job}", Form(token, ("Version", await Version(factory, seeded.Job))))).StatusCode);
        using var upload = new MultipartFormDataContent();
        upload.Add(new StringContent(token), "__RequestVerificationToken");
        upload.Add(new StringContent(await Version(factory, seeded.Job)), "Version");
        upload.Add(new StringContent("Repaired leaking pipe"), "ActionsTaken");
        upload.Add(new StringContent("true"), "Complete");
        upload.Add(new ByteArrayContent([137,80,78,71]), "Photos", "work.png");
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync($"/SupplierPortal/Update/{seeded.Job}", upload)).StatusCode);
        var html = await client.GetStringAsync(path);
        foreach (var value in new[] { "Completed", "Repaired leaking pipe", "25.50", "Maintenance work photo", "Original complaint photo" }) Assert.Contains(value, html);
        foreach (var retired in new[] { "Save progress", "Finish Work</h2>", "Begin Inspection", "Submit for Verification", "Cost for this update" }) Assert.DoesNotContain(retired, html);
        Assert.Contains("Complaint worker", await client.GetStringAsync("/SupplierPortal/Completed"));
        Assert.DoesNotContain("Complaint worker", await client.GetStringAsync("/SupplierPortal/Jobs"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PostAsync($"/SupplierPortal/Update/{seeded.Job}", Form(token,
            ("Version", await Version(factory, seeded.Job)), ("ActionsTaken", "Overwrite"), ("Complete", "true")))).StatusCode);
        await factory.WithDbContextAsync(async db => {
            var job = await db.Requests.FindAsync(seeded.Job);
            Assert.NotNull(job!.CompletedAt); Assert.NotNull(job.WorkStartedAt);
            Assert.Equal(1000m, job.Amount);
            Assert.Equal(2, await db.SupplierJobEntries.CountAsync(e => e.RequestId == seeded.Job));
            var entry = await db.SupplierJobEntries.SingleAsync(e => e.ActionsTaken == "Repaired leaking pipe");
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/SupplierPortal/Attachment/{seeded.Job}?entryId={entry.Id}")).StatusCode);
            entry.ActionsTaken = "tampered";
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        });
    }

    [Fact]
    public async Task Approval_CannotStealExistingLink_OrApproveTenantIdentity_AndRequiresAntiforgery()
    {
        using var factory = new CustomWebApplicationFactory();
        var first = await Seed(factory, "linked");
        await Identity(factory, "pending", true);
        await Identity(factory, "tenant", false);
        using var staff = factory.CreateAuthenticatedClient("employee", ApplicationRoles.Employee);
        var token = await Token(staff, "/SupplierAccess");
        foreach (var id in new[] { "pending", "tenant" })
            await staff.PostAsync("/SupplierAccess/Approve", Form(token, ("applicationUserId", id), ("supplierId", first.Supplier.ToString())));
        await factory.WithDbContextAsync(async db => Assert.Equal("linked", (await db.Suppliers.FindAsync(first.Supplier))!.ApplicationUserId));
        Assert.Equal(HttpStatusCode.BadRequest, (await staff.PostAsync("/SupplierAccess/Reject", new FormUrlEncodedContent(new Dictionary<string,string> { ["applicationUserId"] = "linked" }))).StatusCode);
        using var supplier = factory.CreateAuthenticatedClient("linked", ApplicationRoles.Supplier);
        Assert.Equal(HttpStatusCode.BadRequest, (await supplier.PostAsync($"/SupplierPortal/Update/{first.Job}", new FormUrlEncodedContent(new Dictionary<string,string> { ["ActionsTaken"] = "Work", ["Cost"] = "0" }))).StatusCode);
    }

    [Theory]
    [InlineData("-1", "invoice.png")]
    [InlineData("1.234", "invoice.png")]
    [InlineData("1", "invoice.html")]
    public async Task InvalidUpdates_DoNotChangeJobOrHistory(string cost, string fileName)
    {
        using var factory = new CustomWebApplicationFactory();
        var data = await Seed(factory, "invalid");
        using var client = factory.CreateAuthenticatedClient("invalid", ApplicationRoles.Supplier);
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(await Token(client, $"/SupplierPortal/Details/{data.Job}")), "__RequestVerificationToken");
        form.Add(new StringContent("Attempted work"), "ActionsTaken");
        form.Add(new StringContent(cost), "Cost");
        form.Add(new ByteArrayContent([1,2,3]), "Invoice", fileName);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.PostAsync($"/SupplierPortal/Update/{data.Job}", form)).StatusCode);
        await factory.WithDbContextAsync(async db => Assert.Equal(1, await db.SupplierJobEntries.CountAsync(e => e.RequestId == data.Job)));
    }

    [Fact]
    public async Task Dashboard_FiltersAllJobsBeforePagination_AndKeepsActionsScoped()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await Seed(factory, "dashboard-worker");
        await factory.WithDbContextAsync(async db =>
        {
            var original = await db.Requests.FindAsync(seeded.Job);
            for (var i = 0; i < 24; i++)
            {
                var request = TestDataBuilder.Request(original!.ProjectId!.Value, original.UnitId!.Value, seeded.Supplier, original.TypeOfServiceId);
                request.Description = i == 23 ? "Tenant approval example" : i == 22 ? "Employee approval example" : "New repair example";
                request.State = i >= 22 ? StateOfRequest.AwaitingApproval : StateOfRequest.SupplierAssigned;
                request.CoverageType = i == 23 ? CoverageType.TenantPaid : i == 22 ? CoverageType.OwnerExtraCharge : null;
                db.Add(request);
            }
            await db.SaveChangesAsync();
        });
        using var client = factory.CreateAuthenticatedClient("dashboard-worker", ApplicationRoles.Supplier);
        var overview = await client.GetStringAsync("/SupplierPortal");
        Assert.Contains("Jobs Requiring Action", overview);
        Assert.Contains("Tenant Approval", overview);
        Assert.Contains("Employee Approval", overview);
        Assert.Contains("Awaiting Verification", overview);
        Assert.True(overview.IndexOf("id=\"jobs-heading\"", StringComparison.Ordinal) < overview.IndexOf("id=\"contracts-heading\"", StringComparison.Ordinal));
        var waiting = await client.GetStringAsync("/SupplierPortal/Jobs?filter=waiting");
        Assert.Contains("Tenant approval example", waiting);
        Assert.Contains("Employee approval example", waiting);
        Assert.DoesNotContain("New repair example", waiting);
        var tenant = await client.GetStringAsync("/SupplierPortal/Jobs?filter=tenant");
        Assert.Contains("Tenant approval example", tenant);
        Assert.DoesNotContain("Employee approval example", tenant);
        var empty = await client.GetStringAsync("/SupplierPortal/Jobs?filter=verification");
        Assert.Contains("No jobs match this view", empty);
        var details = await client.GetStringAsync($"/SupplierPortal/Details/{seeded.Job}");
        Assert.Contains("Contractor Action", details);
        Assert.Contains("Tenant Responsibility", details);
        Assert.Contains("Company Extra Expense", details);
        Assert.DoesNotContain("Submit for Verification", details);
    }

    private static async Task Identity(CustomWebApplicationFactory factory, string id, bool supplier, string? role = null)
    {
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
        var user = new Users { Id = id, UserName = $"{id}@example.test", Email = $"{id}@example.test", FullName = id, IsSupplierAccount = supplier };
        Assert.True((await manager.CreateAsync(user, "PortalPass123!")).Succeeded);
        Assert.True((await manager.AddToRoleAsync(user, role ?? (supplier ? ApplicationRoles.Supplier : ApplicationRoles.User))).Succeeded);
    }

    private static async Task<(int Supplier, int Job, int Entry)> Seed(CustomWebApplicationFactory factory, string id)
    {
        await Identity(factory, id, true);
        (int Supplier, int Job, int Entry) result = default;
        await factory.WithDbContextAsync(async db =>
        {
            await TestDataBuilder.SeedAuditUserAsync(db);
            var supplier = TestDataBuilder.Supplier(); supplier.Name = "Supplier " + id; supplier.ApplicationUserId = id;
            var project = TestDataBuilder.Project("Building " + id);
            var type = TestDataBuilder.ServiceType();
            db.AddRange(supplier, project, type); await db.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id, "Unit " + id); db.Add(unit); await db.SaveChangesAsync();
            var request = TestDataBuilder.Request(project.Id, unit.Id, supplier.Id, type.Id); request.Description = "Complaint " + id; request.State = StateOfRequest.SupplierAssigned;
            using var scope = factory.Services.CreateScope();
            var storage = scope.ServiceProvider.GetRequiredService<IFileStorageService>();
            using var stream = new MemoryStream([1, 2, 3]);
            request.AttachmentKey = storage.Save(new FormFile(stream, 0, 3, "photo", "photo.png"), "requests");
            db.Add(request);
            db.Add(TestDataBuilder.Audit(new SupplierContract { SupplierId = supplier.Id, ProjectId = project.Id, StartDate = DateTime.Today.AddDays(-1), EndDate = DateTime.Today.AddDays(10), Amount = 123, CopyAtt = "" }));
            await db.SaveChangesAsync();
            var entry = new SupplierJobEntry { RequestId = request.Id, SupplierId = supplier.Id, ActionsTaken = "Inspected", RecordedAt = DateTime.UtcNow };
            db.Add(entry); await db.SaveChangesAsync();
            result = (supplier.Id, request.Id, entry.Id);
        });
        return result;
    }

    private static async Task<string> Version(CustomWebApplicationFactory factory, int id)
    {
        var version = Guid.Empty;
        await factory.WithDbContextAsync(async db => version = await db.Requests.Where(r => r.Id == id).Select(r => r.Version).SingleAsync());
        return version.ToString();
    }

    private static FormUrlEncodedContent Form(string token, params (string Key, string Value)[] fields) =>
        new(fields.Select(f => new KeyValuePair<string,string>(f.Key, f.Value)).Append(new("__RequestVerificationToken", token)));
    private static async Task<string> Token(HttpClient client, string path) => ExtractToken(await client.GetStringAsync(path));
    private static string ExtractToken(string html) => WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
}
