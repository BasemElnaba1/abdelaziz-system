using System.Net;
using System.Text.RegularExpressions;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Security;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HossamFullAuth.Tests.Integration.Suppliers;

public sealed class SupplierContractPaymentHttpTests
{
    [Fact]
    public async Task Create_ValidatesTotal_RetainsDraft_AndShowsPaymentDetailsInExpenses()
    {
        using var factory = new CustomWebApplicationFactory();
        int supplierId = 0, serviceId = 0, projectId = 0;
        await factory.WithDbContextAsync(async db =>
        {
            await TestDataBuilder.SeedAuditUserAsync(db);
            var supplier = TestDataBuilder.Supplier(); var service = TestDataBuilder.ServiceType(); var project = TestDataBuilder.Project();
            db.AddRange(supplier, service, project); await db.SaveChangesAsync();
            db.Add(TestDataBuilder.Audit(new SupplierServices { SupplierId = supplier.Id, TypeOfServiceId = service.Id }));
            await db.SaveChangesAsync(); supplierId = supplier.Id; serviceId = service.Id; projectId = project.Id;
        });
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var html = await client.GetStringAsync("/SupplierContract/Create");
        var token = Token(html);
        var data = new Dictionary<string,string> {
            ["__RequestVerificationToken"] = token, ["SupplierId"] = supplierId.ToString(),
            ["TypeOfServiceIds"] = serviceId.ToString(), ["ProjectId"] = projectId.ToString(),
            ["StartDate"] = "2026-01-01", ["EndDate"] = "2026-12-31", ["Amount"] = "100.00", ["NumberOfPayments"] = "2",
            ["Payments[0].Amount"] = "40.01", ["Payments[0].DueDate"] = "2026-02-15", ["Payments[0].BankName"] = "First bank",
            ["Payments[0].BankAccountNumber"] = "000011", ["Payments[0].ChequeNumber"] = "000101",
            ["Payments[1].Amount"] = "59.98", ["Payments[1].DueDate"] = "2026-04-15", ["Payments[1].BankName"] = "Second bank",
            ["Payments[1].BankAccountNumber"] = "000022", ["Payments[1].ChequeNumber"] = "000202",
            ["Payments[0].IsDone"] = "true", ["Payments[0].BankAccountsId"] = "999", ["Payments[0].RequiresBankAccountTransaction"] = "true"
        };
        var invalid = await client.PostAsync("/SupplierContract/Create", new FormUrlEncodedContent(data));
        Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
        html = await invalid.Content.ReadAsStringAsync();
        Assert.Contains("Installment amounts must equal", html);
        Assert.Contains("000202", html); Assert.Contains("Second bank", html); Assert.Contains("2026-04-15", html);
        await factory.WithDbContextAsync(async db => Assert.Empty(await db.SupplierContracts.ToListAsync()));
        data["Payments[1].Amount"] = "59.99";
        var response = await client.PostAsync("/SupplierContract/Create", new FormUrlEncodedContent(data));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var expenseId = 0;
        await factory.WithDbContextAsync(async db =>
        {
            var expenses = await db.Expenses.OrderBy(e => e.Id).ToListAsync();
            Assert.Equal(2, expenses.Count); Assert.Equal(100m, expenses.Sum(e => e.Amount));
            Assert.All(expenses, e => { Assert.False(e.IsDone); Assert.False(e.RequiresBankAccountTransaction); Assert.Null(e.BankAccountsId); });
            Assert.Empty(await db.BankAccountTransactions.ToListAsync());
            expenseId = expenses[1].Id;
        });
        html = await client.GetStringAsync($"/Expenses/Details/{expenseId}");
        Assert.Contains("Second bank", html); Assert.Contains("000022", html); Assert.Contains("000202", html); Assert.Contains("15 Apr 2026", html);
        var index = await client.GetStringAsync("/Expenses");
        Assert.Contains("Second bank", index); Assert.Contains("000022", index); Assert.Contains("000202", index); Assert.Contains("15 Apr 2026", index);
        var edit = await client.GetStringAsync($"/Expenses/Edit/{expenseId}");
        Assert.Contains("name=\"Form.BankName\"", edit); Assert.Contains("000202", edit);
        var version = Regex.Match(edit, "name=\"Form.Version\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var update = new Dictionary<string,string> {
            ["__RequestVerificationToken"] = Token(edit), ["Form.Id"] = expenseId.ToString(), ["Form.Version"] = version,
            ["Form.Amount"] = "59.99", ["Form.Date"] = "2026-01-01", ["Form.Description"] = "Installment two",
            ["Form.DueDate"] = "2026-05-20", ["Form.BankName"] = "Edited bank", ["Form.BankAccountNumber"] = "000033", ["Form.ChequeNumber"] = "000303"
        };
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync($"/Expenses/Edit/{expenseId}", new FormUrlEncodedContent(update))).StatusCode);
        html = await client.GetStringAsync($"/Expenses/Details/{expenseId}");
        Assert.Contains("Edited bank", html); Assert.Contains("000303", html); Assert.Contains("20 May 2026", html);
    }

    [Fact]
    public async Task Migration_PreservesExistingPendingAndPaidExpenses()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync();
        await TestDataBuilder.SeedAuditUserAsync(db);
        var supplier = TestDataBuilder.Supplier(); var project = TestDataBuilder.Project();
        db.AddRange(supplier, project); await db.SaveChangesAsync();
        var contract = TestDataBuilder.Audit(new SupplierContract {
            SupplierId = supplier.Id, ProjectId = project.Id, StartDate = DateTime.Today, EndDate = DateTime.Today.AddYears(1),
            Amount = 100, NOOfPayment = 2, CopyAtt = ""
        });
        db.Add(contract); await db.SaveChangesAsync();
        foreach (var paid in new[] { false, true })
            db.Add(TestDataBuilder.Audit(new HossamFullAuth.Models.Entities.Expenses {
                SupplierContractId = contract.Id, Amount = 50, Date = DateTime.Today, IsDone = paid, ReceiptAtt = "", ApprovalAtt = "", Description = "Historical expense"
            }));
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        await migrator.MigrateAsync("20260916201029_AddSupplierGoods");
        await migrator.MigrateAsync();
        var expenses = await db.Expenses.OrderBy(e => e.Id).ToListAsync();
        Assert.Equal(2, expenses.Count); Assert.False(expenses[0].IsDone); Assert.True(expenses[1].IsDone);
        Assert.All(expenses, e => { Assert.Equal(50m, e.Amount); Assert.Null(e.DueDate); Assert.Null(e.BankName); Assert.Null(e.BankAccountNumber); Assert.Null(e.ChequeNumber); });
        Assert.Empty(await db.BankAccountTransactions.ToListAsync());
    }

    private static string Token(string html) => WebUtility.HtmlDecode(Regex.Match(html,
        "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
}
