using HossamFullAuth.Data;
using HossamFullAuth.Models;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Request;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.SupplierPortal;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Requests;
public sealed class SupplierVerificationTests
{
    [Theory]
    [InlineData(CoverageType.IncludedInContract)]
    [InlineData(CoverageType.TenantPaid)]
    [InlineData(CoverageType.OwnerExtraCharge)]
    public async Task ReviewApprovalStartCompletion_HasOneFixedCostAndOneCompletion(CoverageType payer)
    {
        await using var f = await Fixture.Create();
        Assert.False((await f.Supplier.StartSupplierWorkAsync(f.Id, f.Version)).Succeeded);
        Assert.False((await f.Supplier.QuoteAsync(f.Id, f.Version, 125, "Repair", coverage: null)).Succeeded);
        Assert.True((await f.Supplier.QuoteAsync(f.Id, f.Version, 125, "Repair", coverage: payer)).Succeeded);
        Assert.NotNull(f.Job.SupplierReviewedAt);
        Assert.False((await f.Supplier.QuoteAsync(f.Id, f.Version, 200, "Changed", coverage: payer)).Succeeded);
        Assert.False((await f.Supplier.RecordSupplierWorkAsync(f.Id, f.Update(true))).Succeeded);
        if (payer != CoverageType.IncludedInContract)
        {
            Assert.Equal(StateOfRequest.AwaitingApproval, f.Job.State);
            Assert.False((await f.Supplier.StartSupplierWorkAsync(f.Id, f.Version)).Succeeded);
            Assert.False((await f.Supplier.ApproveCostAsync(f.Id, f.Version)).Succeeded);
            var approver = payer == CoverageType.TenantPaid ? f.Service("tenant", ApplicationRoles.User) : f.Staff;
            var wrong = payer == CoverageType.TenantPaid ? f.Staff : f.Service("tenant", ApplicationRoles.User);
            Assert.False((await wrong.ApproveCostAsync(f.Id, f.Version)).Succeeded);
            Assert.True((await approver.ApproveCostAsync(f.Id, f.Version)).Succeeded);
            Assert.False((await approver.ApproveCostAsync(f.Id, f.Version)).Succeeded);
        }
        else Assert.Equal("Auto-approved", f.Job.CostApprovedBy);
        Assert.Equal(StateOfRequest.Approved, f.Job.State);
        Assert.Null(f.Job.WorkStartedAt);
        Assert.True((await f.Supplier.StartSupplierWorkAsync(f.Id, f.Version)).Succeeded);
        Assert.NotNull(f.Job.WorkStartedAt);
        Assert.False((await f.Supplier.StartSupplierWorkAsync(f.Id, f.Version)).Succeeded);
        Assert.False((await f.Supplier.RecordSupplierWorkAsync(f.Id, f.Update(false))).Succeeded);
        var missing = f.Update(true); missing.Photo = null;
        Assert.False((await f.Supplier.RecordSupplierWorkAsync(f.Id, missing)).Succeeded);
        var model = f.Update(true); model.Photos.Add(Photo("second.png"));
        Assert.True((await f.Supplier.RecordSupplierWorkAsync(f.Id, model)).Succeeded);
        Assert.Equal(StateOfRequest.completed, f.Job.State);
        Assert.Equal(125, f.Job.QuotationAmount);
        Assert.NotNull(f.Job.CompletedAt); Assert.Equal(f.Job.CompletedAt, f.Job.CompletedDate);
        Assert.Null(f.Job.PendingVerificationAt);
        Assert.Equal(2, await f.Db.SupplierJobEntries.CountAsync());
        Assert.False((await f.Supplier.RecordSupplierWorkAsync(f.Id, model)).Succeeded);
        Assert.False((await f.Supplier.RecordSupplierWorkAsync(f.Id, f.Update(true))).Succeeded);
        Assert.False((await f.Staff.ReopenAsync(f.Id, f.Version, "Reopen")).Succeeded);
        var expenses = await f.Db.Expenses.ToListAsync();
        if (payer == CoverageType.OwnerExtraCharge)
        {
            var expense = Assert.Single(expenses);
            Assert.Equal(125m, expense.Amount);
            Assert.Equal(f.Id, expense.RequestId);
            Assert.False(expense.IsDone);
        }
        else Assert.Empty(expenses);
        Assert.Empty(await f.Db.RequestVerificationDecisions.ToListAsync());
        var tracking = await f.Staff.GetEmployeeReviewAsync(f.Id);
        Assert.Equal(payer == CoverageType.IncludedInContract ? "Auto-approved" : (await f.Db.Users.SingleAsync(u => u.Id == f.Job.CostApprovedBy)).FullName, tracking!.CostApprovedBy);
        Assert.Equal(f.Job.WorkStartedAt, tracking.WorkStartedAt);
        Assert.Equal(2, tracking.WorkHistory.Count);
    }

    [Theory]
    [InlineData(CoverageType.OwnerExtraCharge)]
    [InlineData(CoverageType.TenantPaid)]
    public async Task TenantCannotSeeCompanyQuotationOrDownloadItsAttachment(CoverageType coverage)
    {
        await using var f = await Fixture.Create();
        Assert.True((await f.Supplier.QuoteAsync(f.Id, f.Version, 125, "Private quotation details",
            coverage: coverage, quotation: Photo())).Succeeded);
        var tenant = f.Service("tenant", ApplicationRoles.User);
        var detail = await tenant.GetForCurrentTenantAsync(f.Id);
        var list = await tenant.GetForCurrentTenantAsync();
        Assert.NotNull(detail);
        Assert.NotNull(list);
        foreach (var item in new[] { detail, Assert.Single(list) })
        {
            Assert.Equal(coverage == CoverageType.OwnerExtraCharge ? (decimal?)null : 125m, item.QuotationAmount);
            Assert.Equal(coverage == CoverageType.OwnerExtraCharge ? null : "Private quotation details", item.QuotationDescription);
        }
        var review = Assert.Single((await f.Staff.EventsAsync(f.Id))!, e => e.Action == "Supplier reviewed / Payment responsibility selected");
        Assert.Contains("125.00", review.Text);
        Assert.Contains((await f.Supplier.EventsAsync(f.Id))!, e => e.Id == review.Id);
        var events = await tenant.EventsAsync(f.Id);
        if (coverage == CoverageType.OwnerExtraCharge)
        {
            Assert.DoesNotContain(events!, e => e.Id == review.Id || (e.Text != null && e.Text.Contains("125.00")));
            Assert.Null(await tenant.EventAttachmentAsync(f.Id, review.Id));
        }
        else
        {
            Assert.Contains(events!, e => e.Id == review.Id);
            Assert.NotNull(await tenant.EventAttachmentAsync(f.Id, review.Id));
        }
        Assert.Equal(125m, (await f.Staff.GetEmployeeReviewAsync(f.Id))!.QuotationAmount);
    }

    [Fact]
    public async Task ReviewAndWorkDatesCannotBeRewritten()
    {
        await using var f = await Fixture.Create();
        await f.Supplier.QuoteAsync(f.Id, f.Version, 0, "Covered repair", coverage: CoverageType.IncludedInContract);
        f.Job.QuotationAmount = 42;
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task RetiredOperationsAndWrongSupplierCannotAdvanceWork()
    {
        await using var f = await Fixture.Create();
        Assert.False((await f.Staff.MoveUnderReviewAsync(f.Id, version: f.Version)).Succeeded);
        Assert.False((await f.Staff.ApproveAsync(f.Id, version: f.Version)).Succeeded);
        Assert.False((await f.Staff.AssignSupplierAsync(f.Id, f.Job.SupplierId!.Value, version: f.Version)).Succeeded);
        Assert.False((await f.Staff.SuperviseAsync(f.Id, f.Version, f.Job.TypeOfServiceId, CoverageType.TenantPaid, null)).Succeeded);
        Assert.False((await f.Staff.VerifySupplierWorkAsync(f.Id, f.Version, true, null)).Succeeded);
        Assert.False((await f.Staff.CompleteAsync(f.Id)).Succeeded);
        Assert.False((await f.Service("other", ApplicationRoles.Supplier).QuoteAsync(f.Id, f.Version, 20, "Repair", coverage: CoverageType.TenantPaid)).Succeeded);
        Assert.False((await f.Supplier.RecordSupplierWorkAsync(f.Id, new() { Version = f.Version, SubmitForVerification = true, ActionsTaken = "Old path", Photo = Photo() })).Succeeded);
    }

    [Fact]
    public async Task FailedCompletionRollsBackAndDeletesUploadedPhotos()
    {
        await using var f = await Fixture.Create(new FailSave(false));
        await f.Supplier.QuoteAsync(f.Id, f.Version, 125, "Repair", coverage: CoverageType.OwnerExtraCharge);
        await f.Staff.ApproveCostAsync(f.Id, f.Version);
        await f.Supplier.StartSupplierWorkAsync(f.Id, f.Version);
        var model = f.Update(true); model.Photos.Add(Photo("second.png"));
        Assert.False((await f.Supplier.RecordSupplierWorkAsync(f.Id, model)).Succeeded);
        Assert.Equal(2, f.Files.Saved.Count);
        Assert.All(f.Files.Saved, key => Assert.False(f.Files.Exists(key)));
        Assert.Null(f.Job.CompletedAt);
        Assert.Equal(StateOfRequest.inprogress, f.Job.State);
        Assert.Empty(await f.Db.SupplierJobEntries.ToListAsync());
        Assert.Empty(await f.Db.Expenses.ToListAsync());
    }

    [Fact]
    public async Task ConcurrentCompletionsHaveExactlyOneWinner()
    {
        await using var f = await Fixture.Create();
        await f.Supplier.QuoteAsync(f.Id, f.Version, 125, "Repair", coverage: CoverageType.OwnerExtraCharge);
        await f.Staff.ApproveCostAsync(f.Id, f.Version);
        await f.Supplier.StartSupplierWorkAsync(f.Id, f.Version);
        var version = f.Version;
        var path = Path.Combine(Path.GetTempPath(), "completion-race-" + Guid.NewGuid() + ".db");
        var connectionString = $"Data Source={path};Pooling=False;Default Timeout=10";
        try
        {
            using (var target = new Microsoft.Data.Sqlite.SqliteConnection(connectionString)) { target.Open(); f.Connection.BackupDatabase(target); }
            async Task<HossamFullAuth.ViewModels.Request.RequestWorkflowResult> Complete()
            {
                await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connectionString).Options, new Actor("supplier", ApplicationRoles.Supplier));
                var service = new ServiceRequestWorkflowService(db, null!, new Actor("supplier", ApplicationRoles.Supplier), new FakeFileStorageService(), NullLogger<ServiceRequestWorkflowService>.Instance);
                return await service.RecordSupplierWorkAsync(f.Id, new() { Version = version, Complete = true, ActionsTaken = "Completed", Photo = Photo() });
            }
            var results = await Task.WhenAll(Task.Run(Complete), Task.Run(Complete));
            Assert.Single(results, r => r.Succeeded);
            await using var check = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connectionString).Options);
            Assert.Equal(1, await check.SupplierJobEntries.CountAsync());
            Assert.Equal(125m, (await check.Expenses.SingleAsync()).Amount);
        }
        finally { File.Delete(path); }
    }
    [Fact]
    public async Task MigrationPreservesEstimatesAndCompletedDates_AndRetiresOldActiveStates()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        var migrator = db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>();
        await migrator.MigrateAsync("20260912174212_AddRequestSupervision");
        await TestDataBuilder.SeedAuditUserAsync(db);
        // Seed the historical schema explicitly; the current model has newer columns.
        var type = TestDataBuilder.ServiceType(); type.Id = 901;
        await db.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO TypeOfServices
            (Id, Name, CreateDate, CreatedByUser, UpdatedByUser, IsDeleted)
            VALUES ({type.Id}, {type.Name}, {DateTime.UtcNow}, {TestDataBuilder.AuditUserId}, {TestDataBuilder.AuditUserId}, 0)");
        var supplier = TestDataBuilder.Supplier();
        db.Add(supplier); await db.SaveChangesAsync();
        var completed = new DateTime(2026, 9, 12, 12, 0, 0, DateTimeKind.Utc);
        foreach (var (id, state, approved) in new[] { (401, StateOfRequest.CompletedNotPaid, true), (402, StateOfRequest.inprogress, true), (403, StateOfRequest.AwaitingApproval, false) })
        {
            await db.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO Requests
                (Id, UniqueColm, Type, Description, Date, NOOfPayment, Amount, State, CreateDate, CreatedByUser, UpdatedByUser, IsDeleted, TypeOfServiceId, SupplierId, Version, Priority, CoverageType, QuotationAmount, CostApprovedAt, CompletedDate, PhotoKeys)
                VALUES ({id}, {'R' + id.ToString()}, 'unit', 'Existing repair', {completed}, 0, 0, {(int)state}, {completed}, {TestDataBuilder.AuditUserId}, {TestDataBuilder.AuditUserId}, 0, {type.Id}, {supplier.Id}, {Guid.NewGuid()}, 0, 2, 125, {(approved ? completed : (DateTime?)null)}, {(id == 401 ? completed : (DateTime?)null)}, '[]')");
        }
        await migrator.MigrateAsync();
        var finished = await db.Requests.SingleAsync(r => r.Id == 401);
        Assert.Equal(StateOfRequest.completed, finished.State);
        Assert.Equal(completed, finished.CompletedAt);
        var approvedRequest = await db.Requests.SingleAsync(r => r.Id == 402);
        Assert.Equal(StateOfRequest.Approved, approvedRequest.State);
        Assert.Null(approvedRequest.WorkStartedAt);
        Assert.Equal(125, approvedRequest.QuotationAmount);
        Assert.Equal(StateOfRequest.AwaitingApproval, (await db.Requests.SingleAsync(r => r.Id == 403)).State);
        Assert.Empty(await db.RequestVerificationDecisions.ToListAsync());
    }

    private sealed class TenantScope(AppDbContext db, string id) : HossamFullAuth.Services.Tenant.ICurrentTenantService
    {
        public Task<Tenant?> GetCurrentTenantAsync(CancellationToken ct = default) => db.Tenants.SingleOrDefaultAsync(t => t.ApplicationUserId == id, ct);
        public Task<bool> CanAccessTenantAsync(int tenantId, CancellationToken ct = default) => db.Tenants.AnyAsync(t => t.Id == tenantId && t.ApplicationUserId == id, ct);
    }
    private sealed class FailSave(bool decisions) : Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesInterceptor
    {
        public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> SavingChangesAsync(
            Microsoft.EntityFrameworkCore.Diagnostics.DbContextEventData eventData, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var db = eventData.Context!;
            if (decisions ? db.ChangeTracker.Entries<RequestVerificationDecision>().Any(e => e.State == EntityState.Added)
                : db.ChangeTracker.Entries<SupplierJobEntry>().Any(e => e.State == EntityState.Added)) throw new DbUpdateException("Injected save failure");
            return ValueTask.FromResult(result);
        }
    }
    private sealed class TrackingStorage : IFileStorageService
    {
        private readonly FakeFileStorageService inner = new();
        public List<string> Saved { get; } = [];
        public string Save(IFormFile file, string category) { var key = inner.Save(file, category); Saved.Add(key); return key; }
        public StoredFile? OpenRead(string key) => inner.OpenRead(key);
        public bool Exists(string key) => inner.Exists(key);
        public void Delete(string key) => inner.Delete(key);
    }

    private static IFormFile Photo(string filename = "photo.png") => new FormFile(new MemoryStream([137,80,78,71,13,10,26,10]), 0, 8, "Photo", filename) { Headers = new HeaderDictionary(), ContentType = "image/png" };
    private sealed class Actor(string id, string role) : ICurrentUser {
        public string? UserId => id; public string? UserName => id; public bool IsAuthenticated => true; public bool IsInRole(string value) => role == value;
    }
    private sealed class Fixture(SqliteTestDatabase database) : IAsyncDisposable
    {
        public AppDbContext Db => database.Context;
        public Microsoft.Data.Sqlite.SqliteConnection Connection => database.Connection;
        public int Id { get; private set; }
        public Request Job => Db.Requests.Single(r => r.Id == Id);
        public Guid Version => Job.Version;
        public TrackingStorage Files { get; } = new();
        public ServiceRequestWorkflowService Staff => Service(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);
        public ServiceRequestWorkflowService Supplier => Service("supplier", ApplicationRoles.Supplier);
        public ServiceRequestWorkflowService Service(string id, string role) => new(Db, new TenantScope(Db, id), new Actor(id, role), Files, NullLogger<ServiceRequestWorkflowService>.Instance);
        public SupplierJobUpdate Update(bool submit) => new() { Version = Version, ActionsTaken = "  Repaired and checked  ", Cost = 0, Photo = submit ? Photo() : null, Complete = submit };
        public static async Task<Fixture> Create(Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor? interceptor = null)
        {
            var f = new Fixture(await SqliteTestDatabase.CreateAsync(interceptor == null ? null : [interceptor])); var db = f.Db;
            await TestDataBuilder.SeedAuditUserAsync(db);
            var user = TestDataBuilder.User("supplier", "supplier@example.test"); user.IsSupplierAccount = true;
            db.Users.AddRange(user, TestDataBuilder.User("tenant", "tenant@example.test"));
            var role = new IdentityRole(ApplicationRoles.Supplier) { NormalizedName = "SUPPLIER" }; db.Roles.Add(role);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
            var supplier = TestDataBuilder.Supplier(); supplier.ApplicationUserId = user.Id;
            var project = TestDataBuilder.Project(); var type = TestDataBuilder.ServiceType(); db.AddRange(supplier, project, type); await db.SaveChangesAsync();
            var unit = TestDataBuilder.Unit(project.Id); db.Add(unit); await db.SaveChangesAsync();
            db.SupplierServices.Add(TestDataBuilder.Audit(new SupplierServices { SupplierId = supplier.Id, TypeOfServiceId = type.Id }));
            db.SupplierContracts.Add(TestDataBuilder.Audit(new SupplierContract { SupplierId = supplier.Id, ProjectId = project.Id, StartDate = DateTime.Today, EndDate = DateTime.Today, CopyAtt = "" }));
            var request = TestDataBuilder.Request(project.Id, unit.Id, supplier.Id, type.Id); request.CreatedByUser = "tenant"; request.State = StateOfRequest.SupplierAssigned;
            var tenant = TestDataBuilder.Tenant(); tenant.ApplicationUserId = "tenant"; db.Add(tenant); await db.SaveChangesAsync();
            request.TenantId = tenant.Id; request.CoverageType = CoverageType.IncludedInContract;
            db.Requests.Add(request); await db.SaveChangesAsync(); f.Id = request.Id; return f;
        }
        public ValueTask DisposeAsync() => database.DisposeAsync();
    }
}
