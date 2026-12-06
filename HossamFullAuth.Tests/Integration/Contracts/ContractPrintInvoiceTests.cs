using System.Net;
using System.Text.Json;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;

namespace HossamFullAuth.Tests.Integration.Contracts;

public sealed class ContractPrintInvoiceTests
{
    [Fact]
    public async Task CreatePageAndPrintInvoiceEndpoint_RenderEnglishA4AcknowledgementWithSeededPartiesAndSixChequeRows()
    {
        using var factory = new CustomWebApplicationFactory();
        int contractId = 0;

        await factory.WithDbContextAsync(async db =>
        {
            await TestDataBuilder.SeedAuditUserAsync(db);
            var owner = TestDataBuilder.Audit(new Owner
            {
                Name = "Rashid Al Maktoum",
                PhoneNo = "+971501119999",
                OfficeNumber = "041119999",
                Address = "Business Bay",
                TrnNo = "TRN-OWN-1"
            });
            var tenant = TestDataBuilder.Tenant("invoice-test");
            tenant.FirstName = "Nadia";
            tenant.LastName = "Saeed";
            tenant.PhoneNo = "+971502228888";
            var deposit = TestDataBuilder.Deposit();
            db.AddRange(owner, tenant, deposit);
            await db.SaveChangesAsync();

            var project = TestDataBuilder.Project("Marina Gate");
            project.OwnerId = owner.Id;
            project.Address = "Dubai Marina";
            db.Projects.Add(project);
            await db.SaveChangesAsync();

            var vacantUnit = TestDataBuilder.Unit(project.Id, "MG-302");
            var leasedUnit = TestDataBuilder.Unit(project.Id, "MG-301");
            db.AddRange(vacantUnit, leasedUnit);
            await db.SaveChangesAsync();

            var contract = TestDataBuilder.Contract(
                leasedUnit.Id,
                tenant.Id,
                deposit.Id,
                new DateTime(2026, 12, 1),
                new DateTime(2027, 11, 30),
                120_000m);
            contract.TypeOfPayment = TypeOfPayment.Cheque;
            db.Contracts.Add(contract);
            await db.SaveChangesAsync();
            contractId = contract.Id;

            var cheque = TestDataBuilder.Audit(new Cheque
            {
                BankName = "Emirates NBD",
                ChequeNo = "CHQ-7001",
                ReceivedDate = new DateTime(2026, 12, 1),
                Amount = 30_000m,
                Status = ChequeStatus.Received,
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                ReturnProofAtt = string.Empty,
                BankStateAtt = string.Empty
            });
            db.Cheques.Add(cheque);
            await db.SaveChangesAsync();

            var payment = TestDataBuilder.Payment(contract.Id, 30_000m, new DateTime(2026, 12, 1), State.PendingPayment);
            payment.Cash = null!;
            payment.TypeOfPayment = TypeOfPayment.Cheque;
            payment.ChqeueId = cheque.Id;
            db.Payments.Add(payment);
            await db.SaveChangesAsync();
        });

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);

        // /Contract/Create renders Preview/Print Invoice triggers, #invoice-print-root, lookup JSON, and flexible toolbar
        var createHtml = await client.GetStringAsync("/Contract/Create");
        Assert.Contains("data-contract-print-invoice", createHtml);
        Assert.Contains("data-contract-preview-invoice", createHtml);
        Assert.Contains("id=\"invoice-print-root\"", createHtml);
        Assert.Contains("data-invoice-lang-toggle", createHtml);
        Assert.Contains("data-invoice-pad-toggle", createHtml);
        Assert.Contains("data-invoice-add-row", createHtml);
        Assert.Contains("contenteditable=\"true\"", createHtml);
        Assert.Contains("contract-invoice-print.js", createHtml);
        Assert.Contains("Rental Contract &amp; Acknowledgement", createHtml);

        const string lookupStartToken = "<script type=\"application/json\" id=\"contractInvoiceLookupData\">";
        var startIndex = createHtml.IndexOf(lookupStartToken, StringComparison.Ordinal);
        Assert.True(startIndex >= 0);
        startIndex += lookupStartToken.Length;
        var endIndex = createHtml.IndexOf("</script>", startIndex, StringComparison.Ordinal);
        Assert.True(endIndex > startIndex);
        using var lookupDoc = JsonDocument.Parse(createHtml[startIndex..endIndex]);
        var projectJson = lookupDoc.RootElement.GetProperty("projects").EnumerateObject().First().Value;
        Assert.Equal("Rashid Al Maktoum", projectJson.GetProperty("ownerName").GetString());
        Assert.Equal("+971501119999", projectJson.GetProperty("ownerPhone").GetString());
        var tenantJson = lookupDoc.RootElement.GetProperty("tenants").EnumerateObject().First().Value;
        Assert.Equal("Nadia Saeed", tenantJson.GetProperty("name").GetString());
        Assert.Equal("+971502228888", tenantJson.GetProperty("phone").GetString());

        // /Contract/PrintInvoice/{id} renders populated A4 acknowledgement with at least 6 numbered rows
        var printResponse = await client.GetAsync($"/Contract/PrintInvoice/{contractId}");
        Assert.Equal(HttpStatusCode.OK, printResponse.StatusCode);
        var printHtml = WebUtility.HtmlDecode(await printResponse.Content.ReadAsStringAsync());

        Assert.Contains("Rental Contract & Acknowledgement", printHtml);
        Assert.Contains("Contract Confirmation & Cheques Receipt Document (Without Tax Number)", printHtml);
        Assert.Contains("Parties Details", printHtml);
        Assert.Contains("Rashid Al Maktoum", printHtml);
        Assert.Contains("+971501119999", printHtml);
        Assert.Contains("Nadia Saeed", printHtml);
        Assert.Contains("+971502228888", printHtml);
        Assert.Contains("MG-301", printHtml);
        Assert.Contains("Marina Gate", printHtml);
        Assert.Contains("01 Dec 2026", printHtml);
        Assert.Contains("30 Nov 2027", printHtml);
        Assert.Contains("CHQ-7001", printHtml);
        Assert.Contains("AED 30,000.00", printHtml);
        Assert.Contains("Emirates NBD", printHtml);
        Assert.Contains(">6<", printHtml);
        Assert.Contains("Owner Signature", printHtml);
        Assert.Contains("Tenant Signature", printHtml);
        Assert.Contains("Real Estate Company Stamp", printHtml);
        Assert.Contains("Page 1 of 1", printHtml);
        Assert.Contains("data-invoice-lang-toggle", printHtml);
        Assert.Contains("data-invoice-add-row", printHtml);
    }
}
