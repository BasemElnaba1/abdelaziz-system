using System.Net;
using HossamFullAuth.Security;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;

namespace HossamFullAuth.Tests.Integration.Payments;

public sealed class PaymentChequeRoutesTests
{
    [Theory]
    [InlineData("/Payment/Cheques/Index")]
    [InlineData("/Payment/Cheques/BankBatches")]
    [InlineData("/Payment/Cheques/Create")]
    public async Task ChequeOperations_AreAvailableUnderPaymentsToStaff(string url)
    {
        using var factory = new CustomWebApplicationFactory();
        using var employee = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        using var owner = factory.CreateAuthenticatedClient("owner", ApplicationRoles.Owner);
        var response = await employee.GetAsync(url);
        if (url.EndsWith("Create"))
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        else
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var location = response.Headers.Location!.OriginalString;
            Assert.StartsWith("/Payment", location);
            Assert.DoesNotContain("/Cheques", location);
            Assert.Contains(url.EndsWith("BankBatches") ? "stage=batches" : "stage=ready", location);
            Assert.Equal(HttpStatusCode.OK, (await employee.GetAsync(location)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task PaymentsPage_LinksToChequeOperationsAndHistory()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var html = await client.GetStringAsync("/Payment/Index");
        foreach (var stage in new[] { "upcoming", "ready", "batches", "cleared", "returned" })
            Assert.Contains($"stage={stage}", html);
        Assert.DoesNotContain("href=\"/Payment/Cheques/BankBatches\"", html);
        Assert.DoesNotContain("href=\"/Payment/Cheques/Index\"", html);
        Assert.DoesNotContain("Record Collection / Cheque Receipt", html);
        Assert.DoesNotContain("href=\"/Payment/Create\"", html);
        Assert.DoesNotContain("href=\"/Payment/Cheques/Create\"", html);
    }

    [Theory]
    [InlineData("ready", "data-batch-selection")]
    [InlineData("batches", "Batch status filters")]
    [InlineData("cleared", "data-initial-status=\"Withdrawn\"")]
    [InlineData("returned", "data-initial-status=\"Returned\"")]
    public async Task Workspace_RendersStageInsidePayments(string stage, string expectedContent)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var html = await client.GetStringAsync($"/Payment/Index?stage={stage}");
        Assert.Contains(expectedContent, html);
        Assert.Contains("Payment workflow", html);
        Assert.DoesNotContain("aria-label=\"Payments and cheques\"", html);
        Assert.DoesNotContain("aria-label=\"Cheque workflow\"", html);
        Assert.DoesNotContain("Record Collection / Cheque Receipt", html);
        if (stage == "ready")
        {
            Assert.Contains("action=\"/Payment/Cheques/CreateBankBatch\"", html);
            Assert.Contains("data-select-visible", html);
            Assert.Contains("data-selection-summary", html);
            Assert.Contains("data-create-batch", html);
        }
        if (stage == "batches")
        {
            foreach (var label in new[] { "All", "Awaiting Bank Result", "Partially Processed", "Completed" })
                Assert.Contains(label, html);
        }
    }
}
