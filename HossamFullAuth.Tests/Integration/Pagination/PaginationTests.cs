using HossamFullAuth.Services.Pagination;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace HossamFullAuth.Tests.Integration.Pagination;

public sealed class PaginationTests
{
    [Fact]
    public async Task TenantSearchFiltersBeforePaging_AndClampsSizeAndPage()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        for (var i = 0; i < 47; i++) database.Context.Tenants.Add(TestDataBuilder.Tenant($"Match{i:D3}"));
        for (var i = 0; i < 10; i++) database.Context.Tenants.Add(TestDataBuilder.Tenant($"Other{i:D3}"));
        await database.Context.SaveChangesAsync();
        var http = new DefaultHttpContext();
        http.Request.QueryString = new QueryString("?q=Match&page=2&pageSize=20");
        var paging = new ListPagination(new HttpContextAccessor { HttpContext = http });
        var service = new CatalogIndexQuery(database.Context, paging);
        var result = await service.TenantsAsync(default);
        Assert.Equal(20, result.Tenants.Count);
        Assert.Equal(47, paging.Model!.TotalRecords);
        Assert.Equal(2, paging.Model.CurrentPage);
        Assert.Equal(3, paging.Model.TotalPages);
        Assert.Equal(21, paging.Model.FirstRecord);
        Assert.Equal(40, paging.Model.LastRecord);
        Assert.All(result.Tenants, t => Assert.Contains("Match", t.Name));
        var ids = result.Tenants.Select(t => t.Id).ToArray();
        Assert.Equal(ids, (await service.TenantsAsync(default)).Tenants.Select(t => t.Id));
        http.Request.QueryString = new QueryString("?q=Match&page=999&pageSize=999");
        result = await service.TenantsAsync(default);
        Assert.Equal(47, result.Tenants.Count);
        Assert.Equal(100, paging.Model.PageSize);
        Assert.Equal(1, paging.Model.CurrentPage);
        http.Request.QueryString = new QueryString("?q=missing&page=-1&pageSize=50");
        Assert.Empty((await service.TenantsAsync(default)).Tenants);
        Assert.Equal(0, paging.Model.TotalRecords);
        Assert.Equal(1, paging.Model.CurrentPage);
        Assert.Equal(50, paging.Model.PageSize);
    }

    [Fact]
    public async Task ReportPagesUnitsButPreservesWholeReportTotals()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var project = TestDataBuilder.Project("Paged Report");
        database.Context.Projects.Add(project);
        await database.Context.SaveChangesAsync();
        for (var i = 0; i < 47; i++) database.Context.Units.Add(TestDataBuilder.Unit(project.Id, $"Unit{i:D3}"));
        await database.Context.SaveChangesAsync();
        var http = new DefaultHttpContext();
        http.Request.QueryString = new QueryString("?page=2&pageSize=20");
        var paging = new ListPagination(new HttpContextAccessor { HttpContext = http });
        var service = new HossamFullAuth.Services.Report.MainReportService(database.UnitOfWork,
            new HossamFullAuth.Services.Payment.PaymentFinancialCollectionEvaluator(database.Context), database.Context, paging);
        var result = await service.BuildPageAsync(new HossamFullAuth.ViewModels.Report.MainReportFilterViewModel
        { ProjectId = project.Id, FromDate = new DateTime(2026, 1, 1), ToDate = new DateTime(2026, 1, 31) }, true);
        Assert.Equal(20, result.Rows.Count);
        Assert.Equal(47, paging.Model!.TotalRecords);
        Assert.Equal(47 * 31, result.Totals.VacantDays);
        Assert.Equal(31m, result.Totals.AverageVacantDays);
        Assert.Equal("Unit020", result.Rows[0].UnitNumber);
    }

    [Fact]
    public async Task ReadyChequesFilterBeforePagingAndKeepAttachments()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        for (var i = 0; i < 47; i++) database.Context.Cheques.Add(TestDataBuilder.Audit(new HossamFullAuth.Models.Entities.Cheque
        {
            ChequeNo = $"MATCH-{i:D3}", BankName = "Bank", ReceivedDate = DateTime.Today.AddDays(-1),
            Amount = 100, CopyAtt = "receipt.png", DateOfCollectAtt = "", BankStateAtt = ""
        }));
        database.Context.Cheques.Add(TestDataBuilder.Audit(new HossamFullAuth.Models.Entities.Cheque
        {
            ChequeNo = "MATCH-FUTURE", BankName = "Bank", ReceivedDate = DateTime.Today.AddDays(2),
            Amount = 100, CopyAtt = "", DateOfCollectAtt = "", BankStateAtt = ""
        }));
        await database.Context.SaveChangesAsync();
        var http = new DefaultHttpContext();
        http.Request.QueryString = new QueryString("?q=MATCH&page=2&pageSize=20");
        var paging = new ListPagination(new HttpContextAccessor { HttpContext = http });
        var service = new HossamFullAuth.Services.Payment.PaymentWorkspaceQuery(database.Context, paging,
            new HossamFullAuth.Services.Payment.PaymentFinancialCollectionEvaluator(database.Context), database.UnitOfWork);
        var result = await service.GetAsync("ready", false, default);
        Assert.Equal(47, paging.Model!.TotalRecords);
        Assert.Equal(20, result.Cheques!.Cheques.Count);
        Assert.All(result.Cheques.Cheques, c => { Assert.True(c.IsReadyForBank); Assert.Equal("receipt.png", c.CopyAtt); });
    }

    [Theory]
    [InlineData("/Tenant/GetAll")]
    [InlineData("/Contract/GetAll")]
    [InlineData("/Unit/GetAll")]
    [InlineData("/Project/GetAllProject")]
    public async Task JsonListsExposePaginationMetadata(string url)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        using var json = System.Text.Json.JsonDocument.Parse(await client.GetStringAsync(url + "?pageSize=50"));
        Assert.Equal(50, json.RootElement.GetProperty("pageSize").GetInt32());
        Assert.True(json.RootElement.GetProperty("items").GetArrayLength() <= 50);
        Assert.Equal(1, json.RootElement.GetProperty("currentPage").GetInt32());
        Assert.True(json.RootElement.TryGetProperty("totalRecords", out _));
        Assert.True(json.RootElement.TryGetProperty("totalPages", out _));
    }

    [Theory]
    [InlineData("/Tenant")]
    [InlineData("/Contract")]
    [InlineData("/Owner")]
    [InlineData("/Project")]
    [InlineData("/Unit")]
    [InlineData("/Supplier")]
    [InlineData("/SupplierContract")]
    [InlineData("/Expenses")]
    [InlineData("/BankAccount")]
    [InlineData("/TypeOfService")]
    public async Task OperationalListsRenderSharedPager(string url)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var response = await client.GetAsync(url + "?pageSize=50");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("data-pagination", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("ready")]
    [InlineData("batches")]
    [InlineData("upcoming")]
    [InlineData("cleared")]
    [InlineData("returned")]
    public async Task WorkflowPartialContainsOnlyContentAndPager(string stage)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var html = await client.GetStringAsync($"/Payment?stage={stage}&partial=true&pageSize=50");
        Assert.Contains($"data-stage=\"{stage}\"", html);
        Assert.Contains("data-pagination", html);
        Assert.DoesNotContain("<main", html);
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("Payment workflow", html);
        Assert.DoesNotContain("Collected This Month", html);
    }

    [Fact]
    public async Task UnitListPagination_PreservesUnitCount_WhenSupplierAccountsExist_AndDefaultsTo100()
    {
        using var factory = new CustomWebApplicationFactory();
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var project = TestDataBuilder.Project("Paged Units Property");
            project.NoofUnits = 25;
            project.UnitsCount = 25;
            context.Projects.Add(project);
            await context.SaveChangesAsync();

            for (var i = 1; i <= 25; i++)
            {
                context.Units.Add(TestDataBuilder.Unit(project.Id, $"U-{i:D3}"));
            }
            await context.SaveChangesAsync();
        });

        using (var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(factory.Services))
        {
            var userManager = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions
                .GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<HossamFullAuth.Models.Users>>(scope.ServiceProvider);
            var supplierUser1 = TestDataBuilder.User("sup-pending-1", "pending1@supplier.test");
            supplierUser1.IsSupplierAccount = true;
            Assert.True((await userManager.CreateAsync(supplierUser1, "Pass123!")).Succeeded);
            Assert.True((await userManager.AddToRoleAsync(supplierUser1, ApplicationRoles.Supplier)).Succeeded);

            var supplierUser2 = TestDataBuilder.User("sup-pending-2", "pending2@supplier.test");
            supplierUser2.IsSupplierAccount = true;
            Assert.True((await userManager.CreateAsync(supplierUser2, "Pass123!")).Succeeded);
            Assert.True((await userManager.AddToRoleAsync(supplierUser2, ApplicationRoles.Supplier)).Succeeded);
        }

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);

        var paged20Html = await client.GetStringAsync("/Unit?pageSize=20");
        Assert.Contains("Showing 1\u201320 of 25", paged20Html);
        Assert.Contains("Supplier account approvals: 2 pending", paged20Html);
        Assert.Matches("""<a href="[^"]*page=2[^"]*"[^>]*>Next</a>""", paged20Html);

        var defaultHtml = await client.GetStringAsync("/Unit");
        Assert.Contains("Showing 1\u201325 of 25", defaultHtml);
        Assert.Matches("""<option value="[^"]*pageSize=100" selected="selected">100</option>""", defaultHtml);
    }
}
