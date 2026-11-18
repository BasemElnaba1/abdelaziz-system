using System.Net;
using System.Text.RegularExpressions;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Expenses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Expenses;

public sealed class RequestExpenseTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Record_UsesRequestContext_PreservesHistory_AndDoesNotPay(bool verified)
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var seed = await Seed(db.Context, verified);
        var service = Service(db);
        var page = await service.GetRequestExpenseAsync(seed.Id);
        Assert.True(page!.CanRecord); Assert.Equal(125m, page.Form.Amount);
        Assert.Equal("Marina Tower", page.PropertyName); Assert.Equal("A-204", page.UnitName);
        Assert.Equal("Tenant original", page.TenantName); Assert.Equal("ABC Maintenance", page.SupplierName);
        Assert.Empty(await db.Context.Expenses.ToListAsync());
        var version = page.Form.Version;
        page.Form.Amount = 110m; page.Form.Notes = "  Employee confirmed invoice  ";
        var result = await service.RecordRequestExpenseAsync(seed.Id, page.Form);
        Assert.True(result.Succeeded, result.Error);
        var expense = await db.Context.Expenses.SingleAsync();
        Assert.Equal(seed.Id, expense.RequestId); Assert.Null(expense.SupplierContractId);
        Assert.Equal(110m, expense.Amount); Assert.False(expense.IsDone); Assert.Null(expense.BankAccountsId);
        Assert.False(expense.RequiresBankAccountTransaction); Assert.Empty(expense.ReceiptAtt);
        Assert.Equal("Employee confirmed invoice", expense.Notes);
        Assert.Equal(1000m, await db.Context.BankAccounts.Select(a => a.AccountValue).SingleAsync());
        Assert.Single(await db.Context.BankAccountTransactions.ToListAsync());
        var request = await db.Context.Requests.SingleAsync();
        Assert.NotEqual(version, request.Version);
        Assert.Equal(verified ? StateOfRequest.CompletedNotPaid : StateOfRequest.inprogress, request.State);
        Assert.Equal(verified, request.VerifiedAt.HasValue);
        Assert.Equal(!verified, request.PendingVerificationAt.HasValue);
        Assert.False((await service.RecordRequestExpenseAsync(seed.Id, page.Form)).Succeeded);
        page.Form.Version = request.Version;
        Assert.False((await service.RecordRequestExpenseAsync(seed.Id, page.Form)).Succeeded);
        Assert.Single(await db.Context.Expenses.ToListAsync());

        // A new contract for a different tenant must not change request/expense context.
        var future = TestDataBuilder.Tenant("future"); var deposit = TestDataBuilder.Deposit();
        db.Context.AddRange(future, deposit); await db.Context.SaveChangesAsync();
        db.Context.Contracts.Add(TestDataBuilder.Contract(request.UnitId!.Value, future.Id, deposit.Id,
            DateTime.Today.AddDays(1), DateTime.Today.AddYears(1)));
        await db.Context.SaveChangesAsync();
        var query = new ExpenseQueryService(db.Context);
        var details = await query.GetDetailsAsync(expense.Id);
        Assert.Equal(seed.TenantId, details!.TenantId); Assert.Equal("Tenant original", details.TenantName);
        Assert.Equal(seed.SupplierId, details.SupplierId); Assert.Equal(seed.ProjectId, details.ProjectId);
        Assert.Equal(seed.UnitId, details.UnitId); Assert.True(details.CanOpenSource);
        Assert.Equal(1, (await query.GetIndexAsync(new() { Search = "Tenant original" })).Summary.ExpenseCount);
        Assert.Equal(0, (await query.GetIndexAsync(new() { TenantId = future.Id })).Summary.ExpenseCount);
        Assert.Equal(1, (await query.GetIndexAsync(new() { TenantId = seed.TenantId, PageSize = 20 })).Summary.ExpenseCount);
        var verifiedAt = request.VerifiedAt;
        var completedAt = request.CompletedDate;
        var pendingAt = request.PendingVerificationAt;
        Assert.True(service.Clear(new ClearExpenseOperationViewModel { Id = expense.Id, Version = expense.Version,
            BankAccountId = await db.Context.BankAccounts.Select(a => a.Id).SingleAsync() }).Succeeded);
        Assert.Equal(890m, await db.Context.BankAccounts.Select(a => a.AccountValue).SingleAsync());
        Assert.Equal(2, await db.Context.BankAccountTransactions.CountAsync());
        Assert.Equal(pendingAt, request.PendingVerificationAt); Assert.Equal(verifiedAt, request.VerifiedAt);
        Assert.Equal(verified ? StateOfRequest.completed : StateOfRequest.PaidNotCompleted, request.State);
        Assert.True(service.Unclear(new UnclearExpenseOperationViewModel { Id = expense.Id, Version = expense.Version }).Succeeded);
        Assert.Equal(1000m, await db.Context.BankAccounts.Select(a => a.AccountValue).SingleAsync());
        Assert.Equal(3, await db.Context.BankAccountTransactions.CountAsync());
        Assert.Equal(pendingAt, request.PendingVerificationAt); Assert.Equal(verifiedAt, request.VerifiedAt);
        if (verified) Assert.Equal(completedAt, request.CompletedDate);

    }

    [Theory]
    [InlineData("assigned")]
    [InlineData("progress")]
    [InlineData("unassigned")]
    [InlineData("missing-evidence")]
    [InlineData("wrong-supplier")]
    [InlineData("self-review")]
    [InlineData("stale")]
    [InlineData("role")]
    [InlineData("invalid-amount")]
    public async Task Record_RejectsInvalidContext(string scenario)
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var seed = await Seed(db.Context);
        var request = await db.Context.Requests.SingleAsync();
        if (scenario == "assigned") { request.State = StateOfRequest.SupplierAssigned; request.PendingVerificationAt = null; }
        if (scenario == "progress") request.PendingVerificationAt = null;
        if (scenario == "unassigned") request.SupplierId = null;
        if (scenario == "wrong-supplier") { var other = TestDataBuilder.Supplier(); db.Context.Add(other); await db.Context.SaveChangesAsync(); request.SupplierId = other.Id; }
        if (scenario == "self-review") request.CreatedByUser = TestDataBuilder.AuditUserId;
        await db.Context.SaveChangesAsync();
        if (scenario == "missing-evidence") await db.Context.Database.ExecuteSqlRawAsync("DELETE FROM SupplierJobEntries");
        var service = Service(db, scenario == "role" ? ApplicationRoles.Supplier : ApplicationRoles.Employee);
        var form = new RecordRequestExpenseViewModel { Version = scenario == "stale" ? Guid.NewGuid() : request.Version,
            Amount = scenario == "invalid-amount" ? -1 : 125, Description = "Confirmed maintenance", Date = DateTime.Today };
        Assert.False((await service.RecordRequestExpenseAsync(seed.Id, form)).Succeeded);
        Assert.Empty(await db.Context.Expenses.ToListAsync()); Assert.Single(await db.Context.BankAccountTransactions.ToListAsync());
    }

    [Fact]
    public async Task ExistingMultipleExpenses_AreHistoryWithTotals_NotOverwritten()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        var seed = await Seed(db.Context);
        db.Context.Expenses.AddRange(TestDataBuilder.Expense(seed.Id, 50, false), TestDataBuilder.Expense(seed.Id, 75, false));
        await db.Context.SaveChangesAsync();
        var page = await Service(db).GetRequestExpenseAsync(seed.Id);
        Assert.False(page!.CanRecord); Assert.Equal(2, page.Expenses.Count); Assert.Equal(125, page.Total); Assert.Equal(0, page.Paid);
        Assert.False((await Service(db).RecordRequestExpenseAsync(seed.Id, page.Form)).Succeeded);
        Assert.Equal(2, await db.Context.Expenses.CountAsync());
    }

    [Fact]
    public async Task Http_RejectsFakeRelationshipsAndDuplicatePost_ProvidesBothNavigationDirections()
    {
        using var factory = new CustomWebApplicationFactory(); Seeded seed = null!;
        await factory.WithDbContextAsync(async db => seed = await Seed(db));
        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        var review = await client.GetStringAsync($"/ServiceRequestQueue/{seed.Id}");
        Assert.Single(Regex.Matches(review, ">Record Expense</a>"));
        var html = await client.GetStringAsync($"/Expenses/FromRequest/{seed.Id}");
        Assert.Contains("Marina Tower", html); Assert.Contains("Tenant original", html);
        var token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        var form = new Dictionary<string, string> { ["__RequestVerificationToken"] = token,
            ["Form.Version"] = seed.Version.ToString(), ["Form.Amount"] = "125", ["Form.Date"] = "2026-09-10",
            ["Form.Description"] = "Employee confirmed", ["Form.RequestId"] = "999999", ["Form.ProjectId"] = "999999",
            ["Form.UnitId"] = "999999", ["Form.TenantId"] = "999999", ["Form.SupplierId"] = "999999",
            ["Form.SupplierContractId"] = "999999", ["Form.IsDone"] = "true", ["Form.BankAccountsId"] = "999999" };
        var response = await client.PostAsync($"/Expenses/FromRequest/{seed.Id}", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var details = await client.GetStringAsync(response.Headers.Location);
        Assert.Contains($"/ServiceRequestQueue/{seed.Id}", details); Assert.Contains("Tenant original", details);
        review = await client.GetStringAsync($"/ServiceRequestQueue/{seed.Id}");
        Assert.Contains("View Expense", review); Assert.DoesNotContain(">Record Expense</a>", review);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/Expenses/FromRequest/{seed.Id}", new FormUrlEncodedContent(form))).StatusCode);
        await factory.WithDbContextAsync(async db => {
            var expense = await db.Expenses.SingleAsync(); Assert.Equal(seed.Id, expense.RequestId);
            Assert.False(expense.IsDone); Assert.Null(expense.SupplierContractId); Assert.Null(expense.BankAccountsId);
            Assert.Single(await db.BankAccountTransactions.ToListAsync());
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/Expenses/FromRequest/{seed.Id}", new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        using var supplier = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Supplier);
        Assert.Equal(HttpStatusCode.Forbidden, (await supplier.GetAsync($"/Expenses/FromRequest/{seed.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Expenses/FromRequest/999999")).StatusCode);
    }


    [Fact]
    public async Task ConcurrentRecord_ProducesOneExpenseAndNoPaymentPosting()
    {
        await using var source = await SqliteTestDatabase.CreateAsync();
        var seed = await Seed(source.Context);
        var path = Path.Combine(Path.GetTempPath(), $"request-expense-{Guid.NewGuid():N}.db");
        try
        {
            await using (var copy = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path}"))
            { await copy.OpenAsync(); source.Connection.BackupDatabase(copy); }
            async Task<ExpenseOperationResult> Attempt()
            {
                await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                    .UseSqlite($"Data Source={path};Default Timeout=15").Options, new Actor(ApplicationRoles.Employee));
                using var uow = new HossamFullAuth.Repositories.UnitOfWork(db);
                var service = new ExpenseOperationsService(uow, new FakeFileStorageService(), NullLogger<ExpenseOperationsService>.Instance,
                    currentUser: new Actor(ApplicationRoles.Employee), context: db);
                return await service.RecordRequestExpenseAsync(seed.Id, new() { Version = seed.Version,
                    Amount = 125, Description = "Confirmed maintenance", Date = DateTime.Today });
            }
            var results = await Task.WhenAll(Task.Run(Attempt), Task.Run(Attempt));
            Assert.Single(results, r => r.Succeeded);
            await using var check = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={path}").Options);
            Assert.Equal(1, await check.Expenses.CountAsync());
            Assert.False(await check.BankAccountTransactions.AnyAsync(p => p.ExpenseId != null));
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public async Task FailedSave_RemovesNewReceipt_AndRollsBackExpenseAndRequest()
    {
        var fail = new FailingSaveChangesInterceptor();
        await using var db = await SqliteTestDatabase.CreateAsync([fail]);
        var seed = await Seed(db.Context, true);
        var storage = new RecordingStorage();
        var service = new ExpenseOperationsService(db.UnitOfWork, storage, NullLogger<ExpenseOperationsService>.Instance,
            currentUser: new Actor(ApplicationRoles.Employee), context: db.Context);
        fail.FailOnNextSave();
        var form = new RecordRequestExpenseViewModel { Version = seed.Version, Amount = 125, Description = "Confirmed",
            ReceiptAttachment = new Microsoft.AspNetCore.Http.FormFile(new MemoryStream([1,2,3]), 0, 3, "receipt", "receipt.png") };
        await Assert.ThrowsAsync<TestPersistenceException>(() => service.RecordRequestExpenseAsync(seed.Id, form));
        Assert.Single(storage.Keys); Assert.False(storage.Exists(storage.Keys.Single()));
        Assert.Empty(await db.Context.Expenses.ToListAsync());
        var request = await db.Context.Requests.SingleAsync(); Assert.Equal(seed.Version, request.Version);
        Assert.Equal(StateOfRequest.completed, request.State); Assert.NotNull(request.VerifiedAt);
    }

    [Fact]
    public async Task InvalidUpload_DoesNotCreateExpense()
    {
        await using var db = await SqliteTestDatabase.CreateAsync(); var seed = await Seed(db.Context);
        var storage = new RecordingStorage { Reject = true };
        var service = new ExpenseOperationsService(db.UnitOfWork, storage, NullLogger<ExpenseOperationsService>.Instance,
            currentUser: new Actor(ApplicationRoles.Employee), context: db.Context);
        var result = await service.RecordRequestExpenseAsync(seed.Id, new() { Version = seed.Version,
            Amount = 125, Description = "Confirmed", ReceiptAttachment = new Microsoft.AspNetCore.Http.FormFile(new MemoryStream([1]), 0, 1, "receipt", "bad.exe") });
        Assert.False(result.Succeeded); Assert.Contains("not allowed", result.Error);
        Assert.Empty(await db.Context.Expenses.ToListAsync());
    }


    [Fact]
    public async Task Migration_UsesRequestDateAndAuthor_NotFutureOccupancy()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        var migrator = db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>();
        await migrator.MigrateAsync("20260910145523_AddSupplierRequestVerification");
        await TestDataBuilder.SeedAuditUserAsync(db);
        var original = TestDataBuilder.Tenant("original"); original.ApplicationUserId = TestDataBuilder.AuditUserId;
        var future = TestDataBuilder.Tenant("future");
        var project = TestDataBuilder.Project(); var deposit = TestDataBuilder.Deposit(); var type = TestDataBuilder.ServiceType();
        db.AddRange(original, future, project, deposit, type); await db.SaveChangesAsync();
        var unit = TestDataBuilder.Unit(project.Id); db.Add(unit); await db.SaveChangesAsync();
        db.Contracts.AddRange(TestDataBuilder.Contract(unit.Id, original.Id, deposit.Id, new DateTime(2025,1,1), new DateTime(2025,12,31)),
            TestDataBuilder.Contract(unit.Id, future.Id, deposit.Id, new DateTime(2026,1,1), new DateTime(2026,12,31)));
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO Requests (Id, UniqueColm, Type, Description, Date, NOOfPayment, Amount, State, CreateDate, CreatedByUser, UpdatedByUser, IsDeleted, TypeOfServiceId, ProjectId, UnitId, Version)
            VALUES (501, 'HISTORICAL-EXPENSE', 'unit', 'Historical request', {new DateTime(2025,6,1)}, 0, 0, {(int)StateOfRequest.completed}, {new DateTime(2025,6,1)}, {TestDataBuilder.AuditUserId}, {TestDataBuilder.AuditUserId}, 0, {type.Id}, {project.Id}, {unit.Id}, {Guid.NewGuid()})");
        await migrator.MigrateAsync();
        var request = await db.Requests.SingleAsync(); Assert.Equal(original.Id, request.TenantId);
        Assert.NotEqual(future.Id, request.TenantId); Assert.Null(request.VerifiedAt);
        Assert.Null(request.AssignedSupplierContractId); Assert.Equal(StateOfRequest.completed, request.State);
        request.TenantId = future.Id;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    private sealed class RecordingStorage : HossamFullAuth.Services.FileStorage.IFileStorageService
    {
        private readonly FakeFileStorageService inner = new();
        public List<string> Keys { get; } = [];
        public bool Reject { get; init; }
        public string Save(Microsoft.AspNetCore.Http.IFormFile file, string category)
        {
            if (Reject) throw new HossamFullAuth.Services.FileStorage.FileValidationException("This file type is not allowed.");
            var key = inner.Save(file, category); Keys.Add(key); return key;
        }
        public bool Exists(string key) => inner.Exists(key);
        public void Delete(string key) => inner.Delete(key);
        public HossamFullAuth.Services.FileStorage.StoredFile? OpenRead(string key) => inner.OpenRead(key);
    }

    private static ExpenseOperationsService Service(SqliteTestDatabase db, string role = ApplicationRoles.Employee) =>
        new(db.UnitOfWork, new FakeFileStorageService(), NullLogger<ExpenseOperationsService>.Instance,
            currentUser: new Actor(role), context: db.Context);
    private sealed class Actor(string role) : ICurrentUser
    {
        public string UserId => TestDataBuilder.AuditUserId;
        public string UserName => "Employee";
        public bool IsAuthenticated => true;
        public bool IsInRole(string candidate) => candidate == role;
    }
    private sealed record Seeded(int Id, Guid Version, int TenantId, int SupplierId, int ProjectId, int UnitId);
    private static async Task<Seeded> Seed(AppDbContext db, bool verified = false)
    {
        await TestDataBuilder.SeedAuditUserAsync(db);
        db.Users.Add(TestDataBuilder.User("request-author", "author@test.com"));
        var project = TestDataBuilder.Project("Marina Tower"); var supplier = TestDataBuilder.Supplier(); supplier.Name = "ABC Maintenance";
        var tenant = TestDataBuilder.Tenant("original"); tenant.ApplicationUserId = "request-author";
        var type = TestDataBuilder.ServiceType();
        var account = TestDataBuilder.Audit(new BankAccounts { AccountName = "Maintenance bank", AccountValue = 1000 });
        db.AddRange(project, supplier, tenant, type, account); await db.SaveChangesAsync();
        project.BankAccountsId = account.Id;
        var unit = TestDataBuilder.Unit(project.Id, "A-204"); db.Add(unit); await db.SaveChangesAsync();
        var request = TestDataBuilder.Request(project.Id, unit.Id, supplier.Id, type.Id, 0);
        request.CreatedByUser = "request-author"; request.TenantId = tenant.Id;
        request.PendingVerificationAt = verified ? null : DateTime.UtcNow;
        if (verified) { request.State = StateOfRequest.completed; request.VerifiedAt = request.CompletedDate = DateTime.UtcNow; request.VerifiedByEmployeeId = TestDataBuilder.AuditUserId; }
        db.Add(request); await db.SaveChangesAsync();
        db.SupplierJobEntries.Add(new SupplierJobEntry { RequestId = request.Id, SupplierId = supplier.Id,
            ActionsTaken = "Fixed leaking pipe", PhotoKey = "supplier-jobs/photo.jpg", InvoiceKey = "supplier-jobs/invoice.jpg",
            Cost = 125, IsVerificationSubmission = true, RecordedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        return new(request.Id, request.Version, tenant.Id, supplier.Id, project.Id, unit.Id);
    }
}
