using System.Net;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text.RegularExpressions;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Expenses;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Expenses;

public sealed partial class ExpenseOperationalWorkflowTests
{
    [Theory]
    [InlineData("/Expenses/Edit/1", null, null, HttpStatusCode.Unauthorized)]
    [InlineData("/Expenses/1/Pay", null, null, HttpStatusCode.Unauthorized)]
    [InlineData("/Expenses/1/ReversePayment", null, null, HttpStatusCode.Unauthorized)]
    [InlineData("/Expenses/Edit/1", TestDataBuilder.AuditUserId, ApplicationRoles.Owner, HttpStatusCode.Forbidden)]
    [InlineData("/Expenses/1/Pay", TestDataBuilder.AuditUserId, ApplicationRoles.Owner, HttpStatusCode.Forbidden)]
    [InlineData("/Expenses/1/ReversePayment", TestDataBuilder.AuditUserId, ApplicationRoles.Owner, HttpStatusCode.Forbidden)]
    public async Task OperationalRoutes_RejectAnonymousAndOwner(
        string route,
        string? userId,
        string? role,
        HttpStatusCode expected)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = userId is null
            ? factory.CreateUnauthenticatedClient()
            : factory.CreateAuthenticatedClient(userId, role!);

        Assert.Equal(expected, (await client.GetAsync(route)).StatusCode);
    }

    [Theory]
    [InlineData(ApplicationRoles.Admin)]
    [InlineData(ApplicationRoles.Employee)]
    public async Task EditPendingExpense_UpdatesAllowedFieldsAndRejectsOverposting(string role)
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, role);
        var token = await GetAntiforgeryTokenAsync(client, $"/Expenses/Edit/{seeded.ExpenseId}");

        var response = await client.PostAsync($"/Expenses/Edit/{seeded.ExpenseId}", Form(token,
            ("Form.Id", seeded.ExpenseId.ToString()),
            ("Form.Version", seeded.Version.ToString()),
            ("Form.Amount", "175.50"),
            ("Form.Date", "2026-08-20"),
            ("Form.Description", "Corrected invoice"),
            ("Form.IsDone", "true"),
            ("Form.BankAccountsId", seeded.AllowedAccountId.ToString()),
            ("Form.RequestId", "999999"),
            ("Form.SupplierContractId", "999999")));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await factory.WithDbContextAsync(async context =>
        {
            var expense = await context.Expenses.AsNoTracking().SingleAsync(x => x.Id == seeded.ExpenseId);
            Assert.Equal(175.50m, expense.Amount);
            Assert.Equal(new DateTime(2026, 8, 20), expense.Date);
            Assert.Equal("Corrected invoice", expense.Description);
            Assert.False(expense.IsDone);
            Assert.Null(expense.BankAccountsId);
            Assert.Equal(seeded.RequestId, expense.RequestId);
            Assert.Null(expense.SupplierContractId);
        });
    }

    [Fact]
    public async Task Edit_WithNoNewAttachment_PreservesExistingFiles()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(client, $"/Expenses/Edit/{seeded.ExpenseId}");

        var response = await client.PostAsync($"/Expenses/Edit/{seeded.ExpenseId}", Form(token,
            ("Form.Id", seeded.ExpenseId.ToString()),
            ("Form.Version", seeded.Version.ToString()),
            ("Form.Amount", "100"),
            ("Form.Date", "2026-04-15"),
            ("Form.Description", "Preserve files")));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await factory.WithDbContextAsync(async context =>
        {
            var expense = await context.Expenses.AsNoTracking().SingleAsync(x => x.Id == seeded.ExpenseId);
            Assert.Equal(seeded.ReceiptKey, expense.ReceiptAtt);
            Assert.Equal(seeded.ApprovalKey, expense.ApprovalAtt);
        });
    }

    [Fact]
    public async Task Edit_WithValidAttachment_ReplacesThroughStorageService()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(client, $"/Expenses/Edit/{seeded.ExpenseId}");
        using var content = Multipart(token,
            ("Form.Id", seeded.ExpenseId.ToString()),
            ("Form.Version", seeded.Version.ToString()),
            ("Form.Amount", "100"),
            ("Form.Date", "2026-04-15"),
            ("Form.Description", "New receipt"));
        var file = new ByteArrayContent("%PDF-valid"u8.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue(MediaTypeNames.Application.Pdf);
        content.Add(file, "Form.ReceiptAttachment", "replacement.pdf");

        var response = await client.PostAsync($"/Expenses/Edit/{seeded.ExpenseId}", content);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await factory.WithDbContextAsync(async context =>
        {
            var expense = await context.Expenses.AsNoTracking().SingleAsync(x => x.Id == seeded.ExpenseId);
            Assert.NotEqual(seeded.ReceiptKey, expense.ReceiptAtt);
            Assert.StartsWith("expenses/", expense.ReceiptAtt);
            Assert.True(factory.Services.GetRequiredService<IFileStorageService>().Exists(expense.ReceiptAtt));
        });
    }

    [Fact]
    public async Task Edit_WithStaleVersion_ShowsConflictAndPreservesDatabase()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(client, $"/Expenses/Edit/{seeded.ExpenseId}");

        var response = await client.PostAsync($"/Expenses/Edit/{seeded.ExpenseId}", Form(token,
            ("Form.Id", seeded.ExpenseId.ToString()),
            ("Form.Version", Guid.NewGuid().ToString()),
            ("Form.Amount", "500"),
            ("Form.Date", "2026-08-20"),
            ("Form.Description", "Stale edit")));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("changed by another user", html, StringComparison.OrdinalIgnoreCase);
        await factory.WithDbContextAsync(async context =>
            Assert.Equal(100m, (await context.Expenses.AsNoTracking()
                .SingleAsync(x => x.Id == seeded.ExpenseId)).Amount));
    }

    [Fact]
    public async Task PaidExpense_EditIsReadOnlyAndPostCannotChangeFinancialData()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory, paid: true);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(client, $"/Expenses/Edit/{seeded.ExpenseId}");
        var getHtml = await (await client.GetAsync($"/Expenses/Edit/{seeded.ExpenseId}")).Content.ReadAsStringAsync();

        var post = await client.PostAsync($"/Expenses/Edit/{seeded.ExpenseId}", Form(token,
            ("Form.Id", seeded.ExpenseId.ToString()),
            ("Form.Version", seeded.Version.ToString()),
            ("Form.Amount", "500"),
            ("Form.Date", "2026-08-20"),
            ("Form.Description", "Must not save")));

        Assert.Contains("posting history", getHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, post.StatusCode);
        await factory.WithDbContextAsync(async context =>
            Assert.Equal(100m, (await context.Expenses.AsNoTracking()
                .SingleAsync(x => x.Id == seeded.ExpenseId)).Amount));
    }

    [Fact]
    public async Task PayPage_UsesAssignedPropertyAccountWithoutAccountSelection()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var response = await client.GetAsync($"/Expenses/{seeded.ExpenseId}/Pay");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Property Bank Account", html);
        Assert.Contains($"name=\"Form.BankAccountId\" value=\"{seeded.AllowedAccountId}\"", html);
        Assert.DoesNotContain("<select", html);
        await factory.WithDbContextAsync(async context =>
        {
            var page = await new ExpenseQueryService(context).GetPayPageAsync(seeded.ExpenseId);
            Assert.Equal(seeded.AllowedAccountId, page!.Form.BankAccountId);
            Assert.Equal(seeded.AllowedAccountId, Assert.Single(page.BankAccounts).Id);
        });
    }

    [Fact]
    public async Task Pay_DebitsAllowedAccountExactlyOnceAndUpdatesRequestState()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var token = await GetAntiforgeryTokenAsync(client, $"/Expenses/{seeded.ExpenseId}/Pay");
        var fields = new[]
        {
            ("Form.Id", seeded.ExpenseId.ToString()),
            ("Form.Version", seeded.Version.ToString()),
            ("Form.BankAccountId", seeded.AllowedAccountId.ToString())
        };

        var response = await client.PostAsync($"/Expenses/{seeded.ExpenseId}/Pay", Form(token, fields));
        var second = await client.PostAsync($"/Expenses/{seeded.ExpenseId}/Pay", Form(token, fields));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        await factory.WithDbContextAsync(async context =>
        {
            var expense = await context.Expenses.AsNoTracking().SingleAsync(x => x.Id == seeded.ExpenseId);
            Assert.True(expense.IsDone);
            Assert.Equal(seeded.AllowedAccountId, expense.BankAccountsId);
            Assert.Equal(900m, (await context.BankAccounts.AsNoTracking()
                .SingleAsync(x => x.Id == seeded.AllowedAccountId)).AccountValue);
            Assert.Equal(Models.Enums.StateOfRequest.PaidNotCompleted,
                (await context.Requests.AsNoTracking().SingleAsync(x => x.Id == seeded.RequestId)).State);
        });
    }

    [Fact]
    public async Task Pay_RejectsZeroAmountAndOutOfScopeAccount()
    {
        using var factory = new CustomWebApplicationFactory();
        var zero = await SeedAsync(factory, amount: 0);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var zeroToken = await GetAntiforgeryTokenAsync(client, $"/Expenses/{zero.ExpenseId}/Pay");

        var zeroResponse = await client.PostAsync($"/Expenses/{zero.ExpenseId}/Pay", Form(zeroToken,
            ("Form.Id", zero.ExpenseId.ToString()), ("Form.Version", zero.Version.ToString()),
            ("Form.BankAccountId", zero.AllowedAccountId.ToString())));
        var zeroHtml = await zeroResponse.Content.ReadAsStringAsync();

        Assert.Contains("actual expense amount", zeroHtml, StringComparison.OrdinalIgnoreCase);
        await factory.WithDbContextAsync(async context =>
        {
            var expense = await context.Expenses.SingleAsync(x => x.Id == zero.ExpenseId);
            expense.Amount = 100;
            await context.SaveChangesAsync();
        });
        Guid currentVersion = default;
        await factory.WithDbContextAsync(async context => currentVersion =
            (await context.Expenses.AsNoTracking().SingleAsync(x => x.Id == zero.ExpenseId)).Version);
        var accountToken = await GetAntiforgeryTokenAsync(client, $"/Expenses/{zero.ExpenseId}/Pay");
        var accountResponse = await client.PostAsync($"/Expenses/{zero.ExpenseId}/Pay", Form(accountToken,
            ("Form.Id", zero.ExpenseId.ToString()), ("Form.Version", currentVersion.ToString()),
            ("Form.BankAccountId", zero.UnrelatedAccountId.ToString())));
        var accountHtml = await accountResponse.Content.ReadAsStringAsync();

        Assert.Contains("not authorized for this property", accountHtml, StringComparison.OrdinalIgnoreCase);
        await factory.WithDbContextAsync(async context =>
        {
            Assert.False((await context.Expenses.AsNoTracking().SingleAsync(x => x.Id == zero.ExpenseId)).IsDone);
            Assert.Equal(1_000m, (await context.BankAccounts.AsNoTracking()
                .SingleAsync(x => x.Id == zero.AllowedAccountId)).AccountValue);
        });
    }

    [Fact]
    public async Task PayPage_OnlyListsAccountsAllowedForProperty()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);

        var html = await (await client.GetAsync($"/Expenses/{seeded.ExpenseId}/Pay")).Content.ReadAsStringAsync();

        Assert.Contains("Property Account", html);
        Assert.DoesNotContain("Unrelated Account", html);
    }

    [Fact]
    public async Task PayPage_MissingPropertyAccountScope_ListsNoAccountsOrPayAction()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory, configureProjectAccount: false);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Admin);

        var html = await (await client.GetAsync($"/Expenses/{seeded.ExpenseId}/Pay")).Content.ReadAsStringAsync();

        Assert.Contains("Assign an active bank account to this property", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Property Account", html);
        Assert.DoesNotContain("Unrelated Account", html);
        Assert.DoesNotContain("Confirm Payment", html);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(100, false)]
    [InlineData(100, true)]
    public async Task ExpenseDetails_ShowsTheCorrectPrimaryNextAction(decimal amount, bool paid)
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory, paid: paid, amount: amount);
        using var client = factory.CreateAuthenticatedClient(
            TestDataBuilder.AuditUserId,
            ApplicationRoles.Employee);

        var html = await client.GetStringAsync($"/Expenses/Details/{seeded.ExpenseId}");

        if (paid)
        {
            Assert.Contains(">Paid</span>", html);
            Assert.Contains(">Reverse Payment</a>", html);
            Assert.DoesNotContain(">Pay Expense</a>", html);
            Assert.DoesNotContain(">Enter Expense Details</a>", html);
        }
        else if (amount == 0)
        {
            Assert.Contains(">Enter Expense Details</a>", html);
            Assert.DoesNotContain(">Pay Expense</a>", html);
        }
        else
        {
            Assert.Contains(">Edit Expense</a>", html);
            Assert.Contains(">Pay Expense</a>", html);
            Assert.DoesNotContain(">Enter Expense Details</a>", html);
        }
    }

    [Fact]
    public async Task ReversePayment_CreditsExactlyOnceAndMarksExpensePaymentReversed()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory, paid: true);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var reverseHtml = await client.GetStringAsync($"/Expenses/{seeded.ExpenseId}/ReversePayment");
        Assert.Contains("AED 100.00", reverseHtml);
        Assert.Contains("will be marked Payment Reversed", reverseHtml);
        Assert.Contains("marking this expense as Payment Reversed", reverseHtml);
        Assert.DoesNotContain("returning this expense to Pending", reverseHtml);
        Assert.Contains("financial history will remain protected", reverseHtml);
        Assert.DoesNotContain("will become Pending", reverseHtml);
        Assert.DoesNotContain("href=\"/Request", reverseHtml, StringComparison.OrdinalIgnoreCase);
        var token = await GetAntiforgeryTokenAsync(client, $"/Expenses/{seeded.ExpenseId}/ReversePayment");
        var fields = new[] { ("Form.Id", seeded.ExpenseId.ToString()), ("Form.Version", seeded.Version.ToString()) };

        var response = await client.PostAsync(
            $"/Expenses/{seeded.ExpenseId}/ReversePayment", Form(token, fields));
        var second = await client.PostAsync(
            $"/Expenses/{seeded.ExpenseId}/ReversePayment", Form(token, fields));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        await factory.WithDbContextAsync(async context =>
        {
            var expense = await context.Expenses.AsNoTracking().SingleAsync(x => x.Id == seeded.ExpenseId);
            Assert.False(expense.IsDone);
            Assert.Null(expense.BankAccountsId);
            Assert.Equal(1_000m, (await context.BankAccounts.AsNoTracking()
                .SingleAsync(x => x.Id == seeded.AllowedAccountId)).AccountValue);
        });

        var details = await client.GetStringAsync($"/Expenses/Details/{seeded.ExpenseId}");
        Assert.Contains("Payment Reversed", details);
        Assert.Contains("historical financial facts are read-only", details, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(">Edit Expense</a>", details);
        Assert.DoesNotContain(">Pay Expense</a>", details);
    }

    [Fact]
    public async Task ExpenseWorkspace_FormatsAedAndRendersDormantRequestSourceAsText()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory, amount: 1_000m);
        var supplierId = 0;
        await factory.WithDbContextAsync(async context =>
            supplierId = await context.Requests.AsNoTracking()
                .Where(request => request.Id == seeded.RequestId)
                .Select(request => request.SupplierId ?? 0)
                .SingleAsync());
        using var client = factory.CreateAuthenticatedClient(
            TestDataBuilder.AuditUserId,
            ApplicationRoles.Employee);

        var pages = new[]
        {
            await client.GetStringAsync("/Expenses"),
            await client.GetStringAsync($"/Expenses/Details/{seeded.ExpenseId}"),
            await client.GetStringAsync($"/Expenses/Edit/{seeded.ExpenseId}"),
            await client.GetStringAsync($"/Expenses/{seeded.ExpenseId}/Pay"),
            await client.GetStringAsync($"/Supplier/Details/{supplierId}")
        };

        Assert.All(pages, html =>
        {
            Assert.Contains("AED 1,000.00", html);
            Assert.DoesNotContain("href=\"/Request", html, StringComparison.OrdinalIgnoreCase);
        });
        Assert.Contains("Request ·", pages[1]);
        Assert.Contains("Request ·", pages[2]);
        Assert.Contains("Request ·", pages[3]);
    }

    [Fact]
    public async Task LegacyPaidExpense_ReversePageAndPost_ShowFinancialReviewError()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory, paid: true, ledgerBackedPaid: false);
        using var client = factory.CreateAuthenticatedClient(
            TestDataBuilder.AuditUserId,
            ApplicationRoles.Employee);
        var details = await client.GetStringAsync($"/Expenses/Details/{seeded.ExpenseId}");
        Assert.Contains("Requires Review", details);
        Assert.DoesNotContain(">Edit Expense</a>", details);
        Assert.DoesNotContain(">Pay Expense</a>", details);
        var token = await GetAntiforgeryTokenAsync(
            client,
            $"/Expenses/{seeded.ExpenseId}/ReversePayment");

        var response = await client.PostAsync(
            $"/Expenses/{seeded.ExpenseId}/ReversePayment",
            Form(token,
                ("Form.Id", seeded.ExpenseId.ToString()),
                ("Form.Version", seeded.Version.ToString())));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("requires financial review before reversal", html, StringComparison.OrdinalIgnoreCase);
        await factory.WithDbContextAsync(async context =>
        {
            Assert.True((await context.Expenses.AsNoTracking()
                .SingleAsync(expense => expense.Id == seeded.ExpenseId)).IsDone);
            Assert.Equal(900m, (await context.BankAccounts.AsNoTracking()
                .SingleAsync(account => account.Id == seeded.AllowedAccountId)).AccountValue);
        });
    }

    [Theory]
    [InlineData("Edit")]
    [InlineData("Pay")]
    [InlineData("ReversePayment")]
    public async Task MutationPost_WithoutAntiforgeryToken_IsRejected(string operation)
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory, paid: operation == "ReversePayment");
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var route = operation == "Edit"
            ? $"/Expenses/Edit/{seeded.ExpenseId}"
            : $"/Expenses/{seeded.ExpenseId}/{operation}";

        var response = await client.PostAsync(route, Form(null,
            ("Form.Id", seeded.ExpenseId.ToString()),
            ("Form.Version", seeded.Version.ToString()),
            ("Form.Amount", "100"),
            ("Form.Date", "2026-04-15"),
            ("Form.BankAccountId", seeded.AllowedAccountId.ToString())));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ArchivedPendingExpense_RemainsVisibleButCannotBeEditedOrPaid()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory, archiveSource: true);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);

        var editHtml = await (await client.GetAsync($"/Expenses/Edit/{seeded.ExpenseId}"))
            .Content.ReadAsStringAsync();
        var payHtml = await (await client.GetAsync($"/Expenses/{seeded.ExpenseId}/Pay"))
            .Content.ReadAsStringAsync();

        Assert.Contains("archived source", editHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("archived source", payHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Confirm Payment", payHtml);
    }

    [Fact]
    public async Task PaidSummary_ChangesAfterPaymentAndReturnsAfterReversal()
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory);
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var payToken = await GetAntiforgeryTokenAsync(client, $"/Expenses/{seeded.ExpenseId}/Pay");
        await client.PostAsync($"/Expenses/{seeded.ExpenseId}/Pay", Form(payToken,
            ("Form.Id", seeded.ExpenseId.ToString()), ("Form.Version", seeded.Version.ToString()),
            ("Form.BankAccountId", seeded.AllowedAccountId.ToString())));

        await AssertSummaryAsync(factory, paid: 100m, outstanding: 0m);
        Guid paidVersion = default;
        await factory.WithDbContextAsync(async context => paidVersion =
            (await context.Expenses.AsNoTracking().SingleAsync(x => x.Id == seeded.ExpenseId)).Version);
        var reverseToken = await GetAntiforgeryTokenAsync(client, $"/Expenses/{seeded.ExpenseId}/ReversePayment");
        await client.PostAsync($"/Expenses/{seeded.ExpenseId}/ReversePayment", Form(reverseToken,
            ("Form.Id", seeded.ExpenseId.ToString()), ("Form.Version", paidVersion.ToString())));

        await AssertSummaryAsync(factory, paid: 0m, outstanding: 0m);
        using var scope = factory.Services.CreateScope();
        var query = scope.ServiceProvider.GetRequiredService<IExpenseQueryService>();
        var reversed = Assert.Single((await query.GetIndexAsync(new ExpenseIndexQuery())).Expenses);
        Assert.Equal(ExpenseReportingStatus.PaymentReversed, reversed.Status);
        Assert.Equal("Payment Reversed", reversed.StatusLabel);
    }

    private static async Task AssertSummaryAsync(
        CustomWebApplicationFactory factory,
        decimal paid,
        decimal outstanding)
    {
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IExpenseQueryService>();
        var model = await service.GetIndexAsync(new ExpenseIndexQuery());
        Assert.Equal(100m, model.Summary.TotalExpenses);
        Assert.Equal(paid, model.Summary.TotalPaid);
        Assert.Equal(outstanding, model.Summary.Outstanding);
    }

    [Theory]
    [InlineData("paid")]
    [InlineData("reversed")]
    [InlineData("unpaid")]
    public async Task PaymentAndReversalPreserveCompletedWorkAndFixedEstimate(string phase)
    {
        using var factory = new CustomWebApplicationFactory();
        var seeded = await SeedAsync(factory);
        const string verifier = "expense-work-verifier";
        var pending = DateTime.UtcNow;
        await factory.WithDbContextAsync(async db => {
            db.Users.Add(TestDataBuilder.User(verifier, "verifier@example.test"));
            var request = await db.Requests.SingleAsync(r => r.Id == seeded.RequestId);
            request.CoverageType = CoverageType.OwnerExtraCharge;
            request.QuotationAmount = 100;
            request.CostApprovedAt = pending.AddHours(-2); request.CostApprovedBy = verifier;
            request.SupplierReviewedAt = pending.AddHours(-3); request.WorkStartedAt = pending.AddHours(-1);
            request.CompletedAt = pending; request.CompletedDate = pending; request.State = StateOfRequest.completed;
            db.SupplierJobEntries.Add(new SupplierJobEntry { RequestId = request.Id, SupplierId = request.SupplierId!.Value,
                ActionsTaken = "Completed repair", PhotoKey = "supplier-jobs/photo.png", RecordedAt = pending, Completed = true });
            await db.SaveChangesAsync();
        });
        using var client = factory.CreateAuthenticatedClient(verifier, ApplicationRoles.Employee);
        async Task ExpenseAction(string action, bool succeeds = true)
        {
            Guid version = default;
            await factory.WithDbContextAsync(async db => version = (await db.Expenses.SingleAsync(e => e.Id == seeded.ExpenseId)).Version);
            var token = await GetAntiforgeryTokenAsync(client, $"/Expenses/{seeded.ExpenseId}/{action}");
            Assert.Equal(succeeds ? HttpStatusCode.Redirect : HttpStatusCode.OK, (await client.PostAsync($"/Expenses/{seeded.ExpenseId}/{action}", Form(token,
                ("Form.Id", seeded.ExpenseId.ToString()), ("Form.Version", version.ToString()), ("Form.BankAccountId", seeded.AllowedAccountId.ToString())))).StatusCode);
        }
        if (phase != "unpaid") await ExpenseAction("Pay");
        if (phase == "reversed") await ExpenseAction("ReversePayment");
        await factory.WithDbContextAsync(async db => {
            var request = await db.Requests.SingleAsync(r => r.Id == seeded.RequestId);
            Assert.Equal(StateOfRequest.completed, request.State);
            Assert.Equal(pending, request.CompletedAt); Assert.Equal(pending, request.CompletedDate);
            Assert.Equal(100, request.QuotationAmount);
        });
        await ExpenseAction(phase == "paid" ? "ReversePayment" : "Pay", phase != "reversed");
        await factory.WithDbContextAsync(async db => {
            var request = await db.Requests.SingleAsync(r => r.Id == seeded.RequestId);
            Assert.Equal(StateOfRequest.completed, request.State);
            Assert.Equal(pending, request.CompletedAt); Assert.Equal(pending, request.CompletedDate);
            Assert.Equal(pending.AddHours(-1), request.WorkStartedAt);
            Assert.Equal(100, request.QuotationAmount);
            Assert.Null(request.PendingVerificationAt);
            Assert.Empty(await db.RequestVerificationDecisions.ToListAsync());
        });
    }

    private static async Task<ExpenseWorkflowSeed> SeedAsync(
        CustomWebApplicationFactory factory,
        bool paid = false,
        decimal amount = 100m,
        bool archiveSource = false,
        bool ledgerBackedPaid = true,
        bool configureProjectAccount = true)
    {
        ExpenseWorkflowSeed result = default!;
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var owner = TestDataBuilder.Owner(null!, "Property Owner");
            owner.ApplicationUserId = null;
            var unrelatedOwner = TestDataBuilder.Owner(null!, "Other Owner");
            unrelatedOwner.ApplicationUserId = null;
            var project = TestDataBuilder.Project("Expense Property");
            var supplier = TestDataBuilder.Supplier();
            supplier.Name = "Expense Supplier";
            var service = TestDataBuilder.ServiceType();
            service.Name = "Maintenance";
            context.AddRange(owner, unrelatedOwner, project, supplier, service);
            await context.SaveChangesAsync();

            var allowed = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Property Account",
                AccountValue = paid && !ledgerBackedPaid ? 900m : 1_000m
            });
            var unrelated = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Unrelated Account",
                AccountValue = 1_000m
            });
            context.BankAccounts.AddRange(allowed, unrelated);
            await context.SaveChangesAsync();
            if (configureProjectAccount)
            {
                project.BankAccountsId = allowed.Id;
                await context.SaveChangesAsync();
            }

            var request = TestDataBuilder.Request(project.Id, null, supplier.Id, service.Id);
            request.IsDeleted = archiveSource;
            context.Requests.Add(request);
            await context.SaveChangesAsync();

            var storage = factory.Services.GetRequiredService<IFileStorageService>();
            var receipt = SaveFile(storage, "receipt.pdf");
            var approval = SaveFile(storage, "approval.pdf");
            var expense = TestDataBuilder.Audit(new Models.Entities.Expenses
            {
                RequestId = request.Id,
                Amount = amount,
                Date = new DateTime(2026, 4, 15),
                Description = "Operational expense",
                IsDone = paid && !ledgerBackedPaid,
                BankAccountsId = paid && !ledgerBackedPaid ? allowed.Id : null,
                ReceiptAtt = receipt,
                ApprovalAtt = approval
            });
            context.Expenses.Add(expense);
            await context.SaveChangesAsync();
            if (paid && ledgerBackedPaid)
            {
                var balanceBefore = allowed.AccountValue;
                allowed.AccountValue -= expense.Amount;
                expense.IsDone = true;
                expense.RequiresBankAccountTransaction = true;
                expense.BankAccountsId = allowed.Id;
                context.BankAccountTransactions.Add(TestDataBuilder.Audit(
                    new BankAccountTransaction
                    {
                        BankAccountId = allowed.Id,
                        BankAccount = allowed,
                        TransactionType = BankAccountTransactionType.ExpensePayment,
                        Direction = BankAccountTransactionDirection.Debit,
                        Amount = expense.Amount,
                        BalanceBefore = balanceBefore,
                        BalanceAfter = allowed.AccountValue,
                        TransactionDate = expense.Date,
                        Description = $"Expense #{expense.Id} payment",
                        ExpenseId = expense.Id,
                        Expense = expense
                    }));
                await context.SaveChangesAsync();
            }
            result = new ExpenseWorkflowSeed(
                expense.Id, expense.Version, request.Id, allowed.Id, unrelated.Id, receipt, approval);
        });
        return result;
    }

    private static string SaveFile(IFileStorageService storage, string name)
    {
        var bytes = "%PDF-test"u8.ToArray();
        using var stream = new MemoryStream(bytes);
        return storage.Save(new FormFile(stream, 0, bytes.Length, "file", name)
        {
            Headers = new HeaderDictionary(),
            ContentType = MediaTypeNames.Application.Pdf
        }, "expenses");
    }

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string route)
    {
        var response = await client.GetAsync(route);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        var match = AntiforgeryTokenRegex().Match(html);
        Assert.True(match.Success, $"No anti-forgery token was rendered by {route}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static FormUrlEncodedContent Form(string? token, params (string Key, string Value)[] fields)
    {
        var values = fields.Select(field => new KeyValuePair<string, string>(field.Key, field.Value)).ToList();
        if (token is not null)
            values.Add(new KeyValuePair<string, string>("__RequestVerificationToken", token));
        return new FormUrlEncodedContent(values);
    }

    private static MultipartFormDataContent Multipart(
        string token,
        params (string Key, string Value)[] fields)
    {
        var content = new MultipartFormDataContent();
        content.Add(new StringContent(token), "__RequestVerificationToken");
        foreach (var field in fields) content.Add(new StringContent(field.Value), field.Key);
        return content;
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex AntiforgeryTokenRegex();

    private sealed record ExpenseWorkflowSeed(
        int ExpenseId,
        Guid Version,
        int RequestId,
        int AllowedAccountId,
        int UnrelatedAccountId,
        string ReceiptKey,
        string ApprovalKey);
}
