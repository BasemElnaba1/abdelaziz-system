using System.IO.Compression;
using System.Net;
using System.Xml.Linq;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Export;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;

namespace HossamFullAuth.Tests.Integration.Exports;

public sealed class ListExcelExportTests
{
    private static readonly XNamespace SheetNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    [Fact]
    public async Task ExportsIncludeAllFilteredRows_IgnorePagination_AndRequireAuthentication()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        await factory.WithDbContextAsync(async db =>
        {
            await TestDataBuilder.SeedAuditUserAsync(db);
            var project = TestDataBuilder.Project("Export property");
            var tenant = TestDataBuilder.Tenant();
            var deposit = TestDataBuilder.Deposit();
            var supplier = TestDataBuilder.Supplier();
            var service = TestDataBuilder.ServiceType();
            db.AddRange(project, tenant, deposit, supplier, service);
            await db.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id);
            db.Add(unit);
            await db.SaveChangesAsync();
            for (var i = 0; i < 26; i++)
            {
                var reference = i < 25 ? $"MATCH-{i:D3}" : "EXCLUDED";
                var contract = TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id,
                    new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
                contract.InvoiceNo = reference;
                db.Add(contract);
                db.Add(TestDataBuilder.Audit(new SupplierContract
                {
                    SupplierId = supplier.Id, ProjectId = project.Id, Amount = 100,
                    StartDate = contract.StartDate, EndDate = contract.EndDate,
                    CopyAtt = "", IsClosed = i == 25
                }));
                var request = TestDataBuilder.Request(project.Id, unit.Id, supplier.Id, service.Id);
                request.UniqueColm = reference;
                db.Add(request);
                await db.SaveChangesAsync();
                db.Add(TestDataBuilder.Expense(request.Id, 100, isDone: false));
                db.Add(TestDataBuilder.Payment(contract.Id, 100, new DateTime(2026, 6, 1)));
            }
            await db.SaveChangesAsync();
        });

        var urls = new[]
        {
            "/Contract/ExportExcel?q=MATCH",
            "/Payment/ExportExcel?q=MATCH&method=Cash",
            "/SupplierContract/ExportExcel?status=active",
            "/Expenses/ExportExcel?Search=MATCH",
            "/ServiceRequestQueue/ExportExcel?q=MATCH"
        };
        using var anonymous = factory.CreateUnauthenticatedClient();
        foreach (var url in urls)
        {
            var response = await client.GetAsync(url + "&page=2&pageSize=20");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(ListExcelExport.ContentType, response.Content.Headers.ContentType!.MediaType);
            Assert.Contains(".xlsx", response.Content.Headers.ContentDisposition!.ToString());
            using var archive = new ZipArchive(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
            foreach (var entry in archive.Entries)
            {
                using var stream = entry.Open();
                XDocument.Load(stream); // Every package part must be well-formed XML.
            }
            using var sheet = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            var document = XDocument.Load(sheet);
            Assert.Equal(26, document.Descendants(SheetNs + "row").Count());
            Assert.DoesNotContain("EXCLUDED", document.ToString());
            Assert.NotNull(document.Descendants(SheetNs + "autoFilter").SingleOrDefault());
            var denied = await anonymous.GetAsync(url);
            Assert.True(denied.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Redirect);
        }
    }

    [Theory]
    [InlineData("all", "Payment ID")]
    [InlineData("upcoming", "Payment ID")]
    [InlineData("ready", "Cheque ID")]
    [InlineData("cleared", "Cheque ID")]
    [InlineData("returned", "Cheque ID")]
    [InlineData("batches", "Batch ID")]
    public async Task PaymentExportMatchesWorkflow_AndLinkPreservesFilters(string stage, string firstHeader)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var response = await client.GetAsync($"/Payment/ExportExcel?stage={stage}&q=missing&page=2");
        response.EnsureSuccessStatusCode();
        using var archive = new ZipArchive(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));
        using var stream = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var sheet = XDocument.Load(stream);
        Assert.Equal(firstHeader, sheet.Descendants(SheetNs + "t").First().Value);
        Assert.Single(sheet.Descendants(SheetNs + "row"));
        var html = await client.GetStringAsync($"/Payment?stage={stage}&q=missing&page=2&partial=true");
        Assert.Contains($"/Payment/ExportExcel?stage={stage}&amp;q=missing", html);
    }

    [Fact]
    public void EmptyExportHasHeaders_AndUserTextIsNeverAFormula()
    {
        var bytes = ListExcelExport.Requests([
            new(1, "=HYPERLINK(\"bad\")", "A & B <C>", "Tenant", "Property", "Unit", "Service", DateTime.Today, HossamFullAuth.Models.Enums.StateOfRequest.Submitted)
        ]);
        using var archive = new ZipArchive(new MemoryStream(bytes));
        using var sheet = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var document = XDocument.Load(sheet);
        Assert.Empty(document.Descendants(SheetNs + "f"));
        Assert.Contains("=HYPERLINK", document.Descendants(SheetNs + "t").Select(e => e.Value).Single(v => v.StartsWith("=")));
        Assert.Contains("A & B <C>", document.Descendants(SheetNs + "t").Select(e => e.Value));
        using var empty = new ZipArchive(new MemoryStream(ListExcelExport.Requests([])));
        using var emptySheet = empty.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        Assert.Single(XDocument.Load(emptySheet).Descendants(SheetNs + "row"));
    }
}
