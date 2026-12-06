using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using HossamFullAuth.Security;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Tests.Integration.Tenants;

public sealed partial class TenantCreateModalTests
{
    [Fact]
    public async Task ContractCreate_ModalRendersOptionsUrl_AndCreatesTenantWithoutDuplicates()
    {
        using var factory = new CustomWebApplicationFactory();
        await factory.WithDbContextAsync(async db =>
        {
            await TestDataBuilder.SeedAuditUserAsync(db);
            var project = TestDataBuilder.Project("Modal Seed");
            db.Projects.Add(project);
            db.Tenants.Add(TestDataBuilder.Tenant("initial-seed"));
            await db.SaveChangesAsync();
            db.Units.Add(TestDataBuilder.Unit(project.Id, "U-101"));
            await db.SaveChangesAsync();
        });
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);

        var contractCreateHtml = await client.GetStringAsync("/Contract/Create");
        Assert.Contains("data-tenants-url=\"/Tenant/Options\"", contractCreateHtml);
        Assert.Contains("contract-tenant-modal.js", contractCreateHtml);

        var tokenMatch = AntiforgeryTokenRegex().Match(contractCreateHtml);
        Assert.True(tokenMatch.Success);
        var token = WebUtility.HtmlDecode(tokenMatch.Groups[1].Value);

        async Task<HttpResponseMessage> PostModalCreateAsync(IEnumerable<KeyValuePair<string, string>> fields)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/Tenant/Create")
            {
                Content = new FormUrlEncodedContent(fields.Prepend(new("__RequestVerificationToken", token)))
            };
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");
            return await client.SendAsync(request);
        }

        // Create Individual tenant via modal endpoint
        var firstResponse = await PostModalCreateAsync(
        [
            new("FirstName", "Layla"),
            new("LastName", "Hassan"),
            new("Type", "1"),
            new("PassportNo", "PASS-9001"),
            new("IdNo", "EID-9001"),
            new("PhoneNo", "0501234567"),
            new("OfficeNumber", "041234567"),
            new("Email", "layla.hassan@example.test")
        ]);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        using var createPayload = JsonDocument.Parse(await firstResponse.Content.ReadAsStringAsync());
        var createdId = createPayload.RootElement.GetProperty("tenantId").GetInt32();
        Assert.Equal("Layla Hassan", createPayload.RootElement.GetProperty("tenantName").GetString());

        // /Tenant/Options returns a flat array containing the new tenant
        var optionsJson = await client.GetStringAsync("/Tenant/Options");
        using var optionsDoc = JsonDocument.Parse(optionsJson);
        Assert.Equal(JsonValueKind.Array, optionsDoc.RootElement.ValueKind);
        Assert.Contains(
            optionsDoc.RootElement.EnumerateArray(),
            item => item.GetProperty("id").GetInt32() == createdId
                    && item.GetProperty("name").GetString() == "Layla Hassan");

        // Duplicate Email / Passport / ID must be rejected with 422
        var dupIndividual = await PostModalCreateAsync(
        [
            new("FirstName", "Layla"),
            new("LastName", "Clone"),
            new("Type", "1"),
            new("PassportNo", "pass-9001"),
            new("IdNo", "eid-9001"),
            new("PhoneNo", "0509999999"),
            new("OfficeNumber", "049999999"),
            new("Email", "LAYLA.HASSAN@example.test")
        ]);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, dupIndividual.StatusCode);
        var dupIndividualHtml = await dupIndividual.Content.ReadAsStringAsync();
        Assert.Contains("email address already exists", dupIndividualHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("passport number already exists", dupIndividualHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ID number already exists", dupIndividualHtml, StringComparison.OrdinalIgnoreCase);

        // Create Company tenant, then reject duplicate TRN / License
        var companyResponse = await PostModalCreateAsync(
        [
            new("FirstName", "Al Noor"),
            new("LastName", "Properties"),
            new("Type", "0"),
            new("TrnNo", "TRN-7788"),
            new("LicinseNo", "LIC-7788"),
            new("PhoneNo", "0502223333"),
            new("OfficeNumber", "042223333"),
            new("Email", "alnoor@example.test")
        ]);
        Assert.Equal(HttpStatusCode.OK, companyResponse.StatusCode);

        var dupCompany = await PostModalCreateAsync(
        [
            new("FirstName", "Al Noor"),
            new("LastName", "Branch"),
            new("Type", "0"),
            new("TrnNo", "trn-7788"),
            new("LicinseNo", "lic-7788"),
            new("PhoneNo", "0504445555"),
            new("OfficeNumber", "044445555"),
            new("Email", "branch@example.test")
        ]);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, dupCompany.StatusCode);
        var dupCompanyHtml = await dupCompany.Content.ReadAsStringAsync();
        Assert.Contains("TRN number already exists", dupCompanyHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("license number already exists", dupCompanyHtml, StringComparison.OrdinalIgnoreCase);

        // Verify database contains only the seeded tenant + the 2 unique created tenants
        await factory.WithDbContextAsync(async db =>
            Assert.Equal(3, await db.Tenants.CountAsync(t => !t.IsDeleted)));
    }

    [GeneratedRegex(@"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""")]
    private static partial Regex AntiforgeryTokenRegex();
}
