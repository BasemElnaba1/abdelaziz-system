using System.Text.RegularExpressions;
using HossamFullAuth.Security;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;

namespace HossamFullAuth.Tests.Integration.Pagination;

public sealed class ListFilterRenderingTests
{
    [Theory]
    [InlineData("/Tenant", "data-list-filter", "q")]
    [InlineData("/Contract", "data-list-filter", "expiry")]
    [InlineData("/Unit", "data-list-filter", "floor")]
    [InlineData("/Owner", "data-list-filter", "portfolio")]
    [InlineData("/Project", "data-list-filter", "availability")]
    [InlineData("/Supplier", "name", "serviceTypeId")]
    [InlineData("/SupplierContract", "name", "supplierId")]
    [InlineData("/Expenses", "name", "FromDate")]
    [InlineData("/BankAccount", "name", "q")]
    [InlineData("/ServiceRequestQueue", "name", "q")]
    [InlineData("/Payment?stage=upcoming", "data-filter", "q")]
    [InlineData("/Payment?stage=ready", "data-filter", "account")]
    public async Task ListsRenderLabeledControls_AndPreserveFilterBindings(string url, string attribute, string value)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var html = await client.GetStringAsync(url);

        Assert.Contains("grid grid-cols-1 gap-4 border-b border-slate-100 p-5 sm:grid-cols-2 lg:grid-cols-4", html);
        Assert.Contains("Clear Filters", html);
        Assert.DoesNotContain("list-filter-field=", html);
        Assert.DoesNotContain("list-filter-grid", html);
        Assert.Matches(new Regex("<label class=\"form-field min-w-0\"><span class=\"form-label\">[^<]+</span><(?:input|select)[^>]*"
            + attribute + "=\"" + value + "\"", RegexOptions.Singleline), html);
    }

    [Fact]
    public async Task SharedSearch_KeepsQueryValueAndContext_WhenClearingSearch()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var html = await client.GetStringAsync("/BankAccount?q=checking&page=2&pageSize=50");

        Assert.Contains("value=\"checking\"", html);
        Assert.Contains("name=\"pageSize\" value=\"50\"", html);
        Assert.Contains("href=\"/BankAccount?pageSize=50\"", html);
        Assert.DoesNotContain("type=\"hidden\" name=\"page\"", html);
    }
}
