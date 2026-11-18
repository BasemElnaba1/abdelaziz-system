using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Security;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Properties;

public sealed class PropertyImageTests
{
    [Fact]
    public async Task CreateEditAndReplace_StoreKeysPreserveImageAndServeAuthorizedCards()
    {
        using var factory = new CustomWebApplicationFactory();
        var accountId = await SeedAccount(factory);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);
        var formHtml = await client.GetStringAsync("/Project/Create");
        Assert.Contains("multipart/form-data", formHtml);
        Assert.Contains("name=\"ImageUpload\"", formHtml);
        using var create = await Form(client, accountId, null, "photo.png");
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync("/Project/Create", create)).StatusCode);
        var id = 0;
        string? first = null;
        await factory.WithDbContextAsync(async db => { var p = await db.Projects.SingleAsync(); id = p.Id; first = p.ImagePath; Assert.Equal(accountId, p.BankAccountsId); });
        Assert.StartsWith("property-images/", first);
        var files = factory.Services.GetRequiredService<IFileStorageService>();
        Assert.True(files.Exists(first!));
        Assert.Contains($"/Project/Image/{id}", await client.GetStringAsync("/Project"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/Project/Image/{id}")).StatusCode);
        using var anonymous = factory.CreateUnauthenticatedClient();
        Assert.NotEqual(HttpStatusCode.OK, (await anonymous.GetAsync($"/Project/Image/{id}")).StatusCode);
        using var tenant = factory.CreateAuthenticatedClient("tenant-image-test", ApplicationRoles.User);
        Assert.Equal(HttpStatusCode.Forbidden, (await tenant.GetAsync($"/Project/Image/{id}")).StatusCode);
        using var unchanged = await Form(client, accountId, id, null);
        unchanged.Add(new StringContent("property-images/forged.png"), "ImagePath");
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync("/Project/Edit", unchanged)).StatusCode);
        await factory.WithDbContextAsync(async db => Assert.Equal(first, (await db.Projects.SingleAsync()).ImagePath));
        using var invalidReplacement = await Form(client, accountId, id, "replacement.pdf");
        var rejected = await client.PostAsync("/Project/Edit", invalidReplacement);
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        Assert.Contains($"/Project/Image/{id}", await rejected.Content.ReadAsStringAsync());
        await factory.WithDbContextAsync(async db => Assert.Equal(first, (await db.Projects.SingleAsync()).ImagePath));
        Assert.True(files.Exists(first!));
        using var replacement = await Form(client, accountId, id, "replacement.webp");
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync("/Project/Edit", replacement)).StatusCode);
        await factory.WithDbContextAsync(async db => {
            var p = await db.Projects.SingleAsync(); Assert.NotEqual(first, p.ImagePath); Assert.True(files.Exists(p.ImagePath!));
            Assert.Equal(accountId, p.BankAccountsId); Assert.Empty(await db.ProjectOwners.ToListAsync());
        });
        Assert.False(files.Exists(first!));
    }

    [Theory]
    [InlineData("document.pdf", 10)]
    [InlineData("large.png", 5242881)]
    [InlineData("empty.png", 0)]
    public async Task InvalidImage_DoesNotCreateProperty(string name, int size)
    {
        using var factory = new CustomWebApplicationFactory();
        var account = await SeedAccount(factory);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);
        using var form = await Form(client, account, null, name, size);
        var response = await client.PostAsync("/Project/Create", form);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("field-validation-error", await response.Content.ReadAsStringAsync());
        await factory.WithDbContextAsync(async db => Assert.Empty(await db.Projects.ToListAsync()));
    }

    private static async Task<int> SeedAccount(CustomWebApplicationFactory factory)
    {
        var id = 0;
        await factory.WithDbContextAsync(async db => {
            await TestDataBuilder.SeedAuditUserAsync(db);
            var a = TestDataBuilder.Audit(new BankAccounts { AccountName = "Image Property Account", AccountValue = 0 });
            db.BankAccounts.Add(a); await db.SaveChangesAsync(); id = a.Id;
        });
        return id;
    }

    private static async Task<MultipartFormDataContent> Form(HttpClient client, int account, int? id, string? filename, int size = 16)
    {
        var html = await client.GetStringAsync(id.HasValue ? $"/Project/Edit/{id}" : "/Project/Create");
        var token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        var form = new MultipartFormDataContent();
        foreach (var item in new Dictionary<string, string> {
            ["__RequestVerificationToken"] = token, ["Name"] = "Image Property", ["Address"] = "Test address", ["Emirates"] = "0",
            ["TypeOfProject"] = "2", ["NoofUnits"] = "10", ["ElectricityAndWaterAccounts[0]"] = "EW-1", ["BankAccountId"] = account.ToString()
        }) form.Add(new StringContent(item.Value), item.Key);
        if (id.HasValue) form.Add(new StringContent(id.Value.ToString()), "Id");
        if (filename != null) {
            var file = new ByteArrayContent(new byte[size]); file.Headers.ContentType = new MediaTypeHeaderValue(filename.EndsWith("webp") ? "image/webp" : "image/png");
            form.Add(file, "ImageUpload", filename);
        }
        return form;
    }
}
