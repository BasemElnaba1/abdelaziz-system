using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Cash;
using HossamFullAuth.ViewModels.Payment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Payments;

public sealed partial class PaymentCashOnHandTests
{
    [Fact]
    public async Task CashOnHand_PropertyUnitFilters_AndBulkTransferToBank_WorkEndToEnd()
    {
        using var factory = new CustomWebApplicationFactory();
        int alFalahId = 0, marinaId = 0, unitF1Id = 0, unitF2Id = 0, unitM1Id = 0;
        int cashF1Id = 0, cashF2Id = 0, cashM1Id = 0, alreadyDepositedId = 0, pendingCashId = 0;

        await factory.WithDbContextAsync(async db =>
        {
            await TestDataBuilder.SeedAuditUserAsync(db);
            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Main Operating Account",
                AccountType = PropertyAccountType.Bank,
                AccountValue = 0m
            });
            var alFalahCash = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Al Falah Cash Box",
                AccountType = PropertyAccountType.Cash,
                AccountValue = 0m
            });
            var marinaCash = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Marina Tower Cash Box",
                AccountType = PropertyAccountType.Cash,
                AccountValue = 0m
            });
            db.BankAccounts.AddRange(account, alFalahCash, marinaCash);
            await db.SaveChangesAsync();

            var alFalah = TestDataBuilder.Project("Al Falah Building");
            alFalah.BankAccountsId = account.Id;
            var marina = TestDataBuilder.Project("Marina Tower");
            marina.BankAccountsId = account.Id;
            var tenant = TestDataBuilder.Tenant("cash-e2e");
            var dep1 = TestDataBuilder.Deposit();
            var dep2 = TestDataBuilder.Deposit();
            var dep3 = TestDataBuilder.Deposit();
            db.AddRange(alFalah, marina, tenant, dep1, dep2, dep3);
            await db.SaveChangesAsync();
            alFalahId = alFalah.Id;
            marinaId = marina.Id;

            db.PropertyBankAccounts.AddRange(
                TestDataBuilder.Audit(new PropertyBankAccount
                {
                    ProjectId = alFalah.Id,
                    BankAccountId = alFalahCash.Id,
                    AccountName = alFalahCash.AccountName,
                    AccountType = PropertyAccountType.Cash,
                    RoutingRole = RoutingRole.CashCollection,
                    IsDefault = true,
                    IsActive = true
                }),
                TestDataBuilder.Audit(new PropertyBankAccount
                {
                    ProjectId = marina.Id,
                    BankAccountId = marinaCash.Id,
                    AccountName = marinaCash.AccountName,
                    AccountType = PropertyAccountType.Cash,
                    RoutingRole = RoutingRole.CashCollection,
                    IsDefault = true,
                    IsActive = true
                }));
            await db.SaveChangesAsync();

            var uF1 = TestDataBuilder.Unit(alFalah.Id, "AF-101");
            var uF2 = TestDataBuilder.Unit(alFalah.Id, "AF-102");
            var uM1 = TestDataBuilder.Unit(marina.Id, "MT-201");
            db.AddRange(uF1, uF2, uM1);
            await db.SaveChangesAsync();
            unitF1Id = uF1.Id;
            unitF2Id = uF2.Id;
            unitM1Id = uM1.Id;

            var c1 = TestDataBuilder.Contract(uF1.Id, tenant.Id, dep1.Id, DateTime.Today.AddMonths(-1), DateTime.Today.AddMonths(11));
            var c2 = TestDataBuilder.Contract(uF2.Id, tenant.Id, dep2.Id, DateTime.Today.AddMonths(-1), DateTime.Today.AddMonths(11));
            var c3 = TestDataBuilder.Contract(uM1.Id, tenant.Id, dep3.Id, DateTime.Today.AddMonths(-1), DateTime.Today.AddMonths(11));
            db.AddRange(c1, c2, c3);
            await db.SaveChangesAsync();

            var pF1 = TestDataBuilder.Payment(c1.Id, 60_000m, DateTime.Today, State.PendingPayment);
            var pF2 = TestDataBuilder.Payment(c2.Id, 40_000m, DateTime.Today, State.PendingPayment);
            var pM1 = TestDataBuilder.Payment(c3.Id, 25_000m, DateTime.Today, State.PendingPayment);
            var pMDeposited = TestDataBuilder.Payment(c3.Id, 10_000m, DateTime.Today, State.PendingPayment);
            var pMPending = TestDataBuilder.Payment(c3.Id, 5_000m, DateTime.Today.AddDays(5), State.PendingPayment);
            foreach (var scheduled in new[] { pF1, pF2, pM1, pMDeposited, pMPending })
                scheduled.Cash = null!;
            db.AddRange(pF1, pF2, pM1, pMDeposited, pMPending);
            await db.SaveChangesAsync();

            cashF1Id = pF1.Id;
            cashF2Id = pF2.Id;
            cashM1Id = pM1.Id;
            alreadyDepositedId = pMDeposited.Id;
            pendingCashId = pMPending.Id;
        });

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);

        // Record collected cash payments through the real HTTP Pay flow
        async Task RecordCash(int paymentId, decimal amount, DateTime? dateInsideAccount)
        {
            Guid version = Guid.Empty;
            int contractId = 0;
            DateTime date = DateTime.Today;
            await factory.WithDbContextAsync(async db =>
            {
                var entity = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == paymentId);
                version = entity.Version;
                contractId = entity.ContractId;
                date = entity.Date;
            });

            var payFormHtml = await client.GetStringAsync($"/Payment/Pay/{paymentId}");
            var payTokenMatch = AntiforgeryTokenRegex().Match(payFormHtml);
            Assert.True(payTokenMatch.Success);

            var formFields = new List<KeyValuePair<string, string>>
            {
                new("__RequestVerificationToken", WebUtility.HtmlDecode(payTokenMatch.Groups[1].Value)),
                new("Id", paymentId.ToString()),
                new("Version", version.ToString()),
                new("ContractId", contractId.ToString()),
                new("Date", date.ToString("yyyy-MM-dd")),
                new("Amount", amount.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new("TypeOfPayment", nameof(TypeOfPayment.Cash)),
                new("Cash.Amount", amount.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new("Cash.ReceivedDate", DateTime.Today.ToString("yyyy-MM-dd"))
            };
            if (dateInsideAccount.HasValue)
            {
                formFields.Add(new("Cash.DateInsideAccount", dateInsideAccount.Value.ToString("yyyy-MM-dd")));
            }

            using var payRequest = new HttpRequestMessage(HttpMethod.Post, "/Payment/Pay")
            {
                Content = new FormUrlEncodedContent(formFields)
            };
            var payResponse = await client.SendAsync(payRequest);
            Assert.Equal(HttpStatusCode.Redirect, payResponse.StatusCode);
        }

        await RecordCash(cashF1Id, 60_000m, null);
        await RecordCash(cashF2Id, 40_000m, null);
        await RecordCash(cashM1Id, 25_000m, null);
        await RecordCash(alreadyDepositedId, 10_000m, DateTime.Today);

        // /Payments alias redirects cleanly to /Payment
        var aliasResponse = await client.GetAsync("/Payments");
        Assert.Equal(HttpStatusCode.Redirect, aliasResponse.StatusCode);
        Assert.Equal("/Payment", aliasResponse.Headers.Location?.OriginalString);

        // Unfiltered /Payment shows all Cash on Hand = 60,000 + 40,000 + 25,000 = 125,000.00
        var fullHtml = await client.GetStringAsync("/Payment");
        Assert.Contains("Cash on Hand", fullHtml);
        Assert.Contains("AED 125,000.00", fullHtml);
        Assert.Contains("data-filter=\"property\"", fullHtml);
        Assert.Contains("data-filter=\"unit\"", fullHtml);
        Assert.Contains("Al Falah Building", fullHtml);
        Assert.Contains("Marina Tower", fullHtml);
        Assert.Contains("Transfer to Bank Account", fullHtml);
        Assert.Contains("<option value=\"CashOnHand\">Cash on Hand</option>", fullHtml);
        Assert.Contains("<option value=\"TransferredToBank\">Transferred to Bank</option>", fullHtml);

        // Status filter cleanly separates CashOnHand vs TransferredToBank before bulk transfer
        var cashOnHandBefore = await client.GetStringAsync("/Payment?partial=true&status=CashOnHand");
        Assert.Contains($"Payment #{cashF1Id:D5}", cashOnHandBefore);
        Assert.Contains($"Payment #{cashF2Id:D5}", cashOnHandBefore);
        Assert.Contains($"Payment #{cashM1Id:D5}", cashOnHandBefore);
        Assert.DoesNotContain($"Payment #{alreadyDepositedId:D5}", cashOnHandBefore);
        Assert.DoesNotContain($"Payment #{pendingCashId:D5}", cashOnHandBefore);

        var transferredBefore = await client.GetStringAsync("/Payment?partial=true&status=TransferredToBank");
        Assert.Contains($"Payment #{alreadyDepositedId:D5}", transferredBefore);
        Assert.DoesNotContain($"Payment #{cashF1Id:D5}", transferredBefore);

        // Selecting Al Falah Building updates summary cards and scopes Unit dropdown
        var summaryHtml = await client.GetStringAsync($"/Payment/Summary?property={alFalahId}");
        Assert.Contains("AED 100,000.00", summaryHtml);
        Assert.Contains("Al Falah Building", summaryHtml);

        var alFalahPartial = await client.GetStringAsync($"/Payment?partial=true&property={alFalahId}");
        Assert.Contains($"Payment #{cashF1Id:D5}", alFalahPartial);
        Assert.Contains($"Payment #{cashF2Id:D5}", alFalahPartial);
        Assert.DoesNotContain($"Payment #{cashM1Id:D5}", alFalahPartial);
        Assert.Contains($"<option value=\"{unitF1Id}\">AF-101</option>", alFalahPartial);
        Assert.DoesNotContain($"<option value=\"{unitM1Id}\">", alFalahPartial);

        // Filtering by specific Unit narrows rows to that unit
        var unitPartial = await client.GetStringAsync($"/Payment?partial=true&property={alFalahId}&unit={unitF1Id}");
        Assert.Contains($"Payment #{cashF1Id:D5}", unitPartial);
        Assert.DoesNotContain($"Payment #{cashF2Id:D5}", unitPartial);

        // Transfer Al Falah's two cash payments to bank via POST /Payment/TransferCashToBank
        var tokenMatch = AntiforgeryTokenRegex().Match(fullHtml);
        Assert.True(tokenMatch.Success);
        using var transferRequest = new HttpRequestMessage(HttpMethod.Post, "/Payment/TransferCashToBank")
        {
            Content = new FormUrlEncodedContent(
            [
                new("__RequestVerificationToken", WebUtility.HtmlDecode(tokenMatch.Groups[1].Value)),
                new("paymentIds", cashF1Id.ToString()),
                new("paymentIds", cashF2Id.ToString())
            ])
        };
        transferRequest.Headers.Add("X-Requested-With", "XMLHttpRequest");

        var transferResponse = await client.SendAsync(transferRequest);
        Assert.Equal(HttpStatusCode.OK, transferResponse.StatusCode);
        using var payload = JsonDocument.Parse(await transferResponse.Content.ReadAsStringAsync());
        Assert.True(payload.RootElement.GetProperty("succeeded").GetBoolean());
        Assert.Equal(2, payload.RootElement.GetProperty("transferredCount").GetInt32());
        Assert.Equal(100_000m, payload.RootElement.GetProperty("transferredAmount").GetDecimal());

        // Al Falah Cash on Hand drops to AED 0.00; overall drops to AED 25,000.00
        var updatedAlFalahSummary = await client.GetStringAsync($"/Payment/Summary?property={alFalahId}");
        Assert.Contains("AED 0.00", updatedAlFalahSummary);
        var updatedAllHtml = await client.GetStringAsync("/Payment");
        Assert.Contains("AED 25,000.00", updatedAllHtml);
        Assert.Contains("Transferred to bank", updatedAllHtml);

        // Status filters reflect updated CashOnHand and TransferredToBank rows after bulk transfer
        var cashOnHandAfter = await client.GetStringAsync("/Payment?partial=true&status=CashOnHand");
        Assert.Contains($"Payment #{cashM1Id:D5}", cashOnHandAfter);
        Assert.DoesNotContain($"Payment #{cashF1Id:D5}", cashOnHandAfter);
        Assert.DoesNotContain($"Payment #{cashF2Id:D5}", cashOnHandAfter);

        var transferredAfter = await client.GetStringAsync("/Payment?partial=true&status=TransferredToBank");
        Assert.Contains($"Payment #{cashF1Id:D5}", transferredAfter);
        Assert.Contains($"Payment #{cashF2Id:D5}", transferredAfter);
        Assert.Contains($"Payment #{alreadyDepositedId:D5}", transferredAfter);
        Assert.DoesNotContain($"Payment #{cashM1Id:D5}", transferredAfter);

        // Attempting to transfer an already-transferred or pending payment is rejected atomically
        using var invalidTransfer = new HttpRequestMessage(HttpMethod.Post, "/Payment/TransferCashToBank")
        {
            Content = new FormUrlEncodedContent(
            [
                new("__RequestVerificationToken", WebUtility.HtmlDecode(tokenMatch.Groups[1].Value)),
                new("paymentIds", cashM1Id.ToString()),
                new("paymentIds", pendingCashId.ToString())
            ])
        };
        invalidTransfer.Headers.Add("X-Requested-With", "XMLHttpRequest");
        var invalidResponse = await client.SendAsync(invalidTransfer);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        // Verify database state, collection truth, and bank ledger integrity
        await factory.WithDbContextAsync(async db =>
        {
            var f1 = await db.Payments.Include(p => p.Cash).SingleAsync(p => p.Id == cashF1Id);
            var f2 = await db.Payments.Include(p => p.Cash).SingleAsync(p => p.Id == cashF2Id);
            var m1 = await db.Payments.Include(p => p.Cash).SingleAsync(p => p.Id == cashM1Id);

            Assert.NotNull(f1.Cash!.DateInsideAccount);
            Assert.NotNull(f2.Cash!.DateInsideAccount);
            Assert.Null(m1.Cash!.DateInsideAccount);
        });

        using (var scope = factory.Services.CreateScope())
        {
            var evaluator = scope.ServiceProvider.GetRequiredService<IPaymentFinancialCollectionEvaluator>();
            var evals = await evaluator.EvaluateManyAsync([cashF1Id, cashF2Id, cashM1Id]);
            Assert.Equal(FinancialCollectionStatus.Collected, evals[cashF1Id].Status);
            Assert.Equal(FinancialCollectionStatus.Collected, evals[cashF2Id].Status);
            Assert.Equal(FinancialCollectionStatus.Collected, evals[cashM1Id].Status);

            var ledgerIntegrity = scope.ServiceProvider.GetRequiredService<IBankAccountLedgerIntegrityService>();
            var reports = await ledgerIntegrity.EvaluateAllAsync();
            Assert.NotEmpty(reports);
            Assert.All(reports, report => Assert.True(report.IsHealthy, string.Join("; ", report.Issues.Select(i => i.Message))));
        }
    }

    [GeneratedRegex(@"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""")]
    private static partial Regex AntiforgeryTokenRegex();
}
