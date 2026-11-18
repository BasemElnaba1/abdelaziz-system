using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Identity;
using HossamFullAuth.Models;
using System.Text.RegularExpressions;
using System.Reflection;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.Tests.Integration.Authorization;
using HossamFullAuth.Tests.Integration.Tenants;
using HossamFullAuth.Tests.Integration.Suppliers;
namespace HossamFullAuth.Tests;
public class ResponsiveCaptureTests
{
    [Fact]
    public async Task Capture()
    {
        using var factory = new CustomWebApplicationFactory();
        async Task<object> Seed(Type type, string name, params object[] args) {
            var task = (Task)type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, args)!;
            await task; return task.GetType().GetProperty("Result")!.GetValue(task)!;
        }
        var tenant = await Seed(typeof(TenantPortalDashboardTests), "SeedDashboardScenarioAsync", factory);
        var owner = await Seed(typeof(AuthorizationTests), "SeedOwnerPortfoliosAsync", factory);
        var supplier = ((int Supplier, int Job, int Entry))await Seed(typeof(SupplierPortalTests), "Seed", factory, "responsive-supplier");
        var batchId = 0;
        await factory.WithDbContextAsync(async db => {
            var account = HossamFullAuth.Tests.Builders.TestDataBuilder.Audit(new HossamFullAuth.Models.Entities.BankAccounts { AccountName = "Responsive account" });
            db.Add(account); await db.SaveChangesAsync();
            var batch = HossamFullAuth.Tests.Builders.TestDataBuilder.Audit(new HossamFullAuth.Models.Entities.ChequeBankBatch { BatchNumber = "BATCH-RESPONSIVE-0001", SubmissionDate = DateTime.Today, BankAccountsId = account.Id });
            db.Add(batch); await db.SaveChangesAsync(); batchId = batch.Id;
        });
        Directory.CreateDirectory("/tmp/responsive-pages");
        var staffPaths = new[] {"/Dashboard", "/Project", "/Project/Create", "/Owner", "/Owner/Create", "/Tenant", "/Tenant/Create", "/Unit", "/Contract", "/Contract/Create", "/Payment", "/Payment/Cheques/Index", "/Expenses", "/BankAccount", "/Supplier", "/Supplier/Create", "/SupplierContract", "/SupplierContract/Create", "/ServiceRequestQueue", "/Report", "/TypeOfService"};
        async Task Capture(string role, string user, IEnumerable<string> paths) {
            using var client = factory.CreateAuthenticatedClient(user, role);
            foreach (var path in paths) {
                var response = await client.GetAsync(path);
                if (!response.IsSuccessStatusCode) { await File.AppendAllTextAsync("/tmp/responsive-page-errors.txt", $"{role} {path}: {response.StatusCode}\n"); continue; }
                await File.WriteAllTextAsync("/tmp/responsive-pages/" + role + path.Replace('/', '_').Replace('?', '_') + ".html", await response.Content.ReadAsStringAsync());
            }
        }
        var editPaths = new List<string>();
        await factory.WithDbContextAsync(async db => {
            editPaths.Add("/Owner/Edit/" + await db.Owners.Select(x => x.Id).FirstAsync());
            editPaths.Add("/Tenant/Edit/" + await db.Tenants.Select(x => x.Id).FirstAsync());
            editPaths.Add("/Unit/Edit/" + await db.Units.Select(x => x.Id).FirstAsync());
            editPaths.Add("/Contract/Edit/" + tenant.GetType().GetProperty("CurrentContractId")!.GetValue(tenant));
        });
        await Capture("Admin", "responsive-admin", editPaths);
        await Capture("Admin", "responsive-admin", staffPaths.Concat(new[] {"/FinancialReconciliation", "/Tenant/PortalAccess", "/SupplierAccess", "/Payment/Cheques/BankBatchReceipt/" + batchId}));
        await Capture("Employee", "responsive-employee", staffPaths);
        await Capture("User", "tenant-dashboard-user", new[] {"/TenantPortal", "/TenantPortal/Payments", "/TenantPortal/Cheques", "/MyRequests", "/MyRequests/Create", "/TenantPortal/ContractDetails/" + tenant.GetType().GetProperty("CurrentContractId")!.GetValue(tenant)});
        await Capture("Owner", "owner-a-user", new[] {"/OwnerDashboard", "/OwnerDashboard/Project/" + owner.GetType().GetProperty("ProjectAId")!.GetValue(owner)});
        await Capture("Supplier", "responsive-supplier", new[] {"/SupplierPortal", "/SupplierPortal/Goods", "/SupplierPortal/Details/" + supplier.Job});
        using var anon = factory.CreateUnauthenticatedClient();
        foreach(var path in new[] {"Login", "Register", "ActivateOwnerAccount", "VerifyEmail"}) {
            var response = await anon.GetAsync("/Account/" + path);
            if(response.IsSuccessStatusCode) await File.WriteAllTextAsync("/tmp/responsive-pages/Anonymous_" + path + ".html", await response.Content.ReadAsStringAsync());
        }
        var loginHtml = await anon.GetStringAsync("/Account/Login");
        string Token(string html) => Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var token = Token(loginHtml); Assert.NotEmpty(token);
        var invalid = await anon.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string,string> { ["__RequestVerificationToken"] = token, ["Email"] = "not-an-email", ["Password"] = "" }));
        invalid.EnsureSuccessStatusCode();
        var invalidHtml = await invalid.Content.ReadAsStringAsync();
        Assert.Contains("Password is required", invalidHtml);
        await File.WriteAllTextAsync("/tmp/responsive-pages/Anonymous_Login_Invalid.html", invalidHtml);
        using(var scope = factory.Services.CreateScope()) {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
            var user = HossamFullAuth.Tests.Builders.TestDataBuilder.User("responsive-login-user", "responsive-login@example.test");
            Assert.True((await manager.CreateAsync(user, "Test-Login-789!")).Succeeded);
            Assert.True((await manager.AddToRoleAsync(user, "Admin")).Succeeded);
        }
        var success = await anon.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string,string> { ["__RequestVerificationToken"] = Token(invalidHtml), ["Email"] = "responsive-login@example.test", ["Password"] = "Test-Login-789!" }));
        Assert.Equal(System.Net.HttpStatusCode.Redirect, success.StatusCode);
        Assert.Contains("Dashboard", success.Headers.Location!.ToString());

        using var staff = factory.CreateAuthenticatedClient("responsive-admin", "Admin");
        foreach (var formPath in new[] { "/Owner/Create", editPaths.First(x => x.StartsWith("/Owner/Edit/")) }) {
            var formHtml = await staff.GetStringAsync(formPath);
            var result = await staff.PostAsync(formPath, new FormUrlEncodedContent(new Dictionary<string,string> { ["__RequestVerificationToken"] = Token(formHtml), ["Name"] = "", ["Id"] = formPath.Split('/').Last() }));
            result.EnsureSuccessStatusCode();
            var html = await result.Content.ReadAsStringAsync();
            Assert.Contains("field-validation-error", html);
            await File.WriteAllTextAsync("/tmp/responsive-pages/Admin_" + formPath.Trim('/').Replace('/', '_') + "_Invalid.html", html);
        }

    }
}
