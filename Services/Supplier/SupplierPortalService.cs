using HossamFullAuth.Services.Request;
using System.Data;
using HossamFullAuth.Data;
using HossamFullAuth.Models;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.ViewModels.SupplierPortal;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Supplier;

public sealed partial class SupplierPortalService(AppDbContext db, ICurrentUser currentUser,
    UserManager<Users> users, IFileStorageService files,
    HossamFullAuth.Services.Pagination.ListPagination? pagination = null, IServiceRequestWorkflowService? workflow = null)
{
    private bool IsStaff => currentUser.IsAuthenticated &&
        (currentUser.IsInRole(ApplicationRoles.Admin) || currentUser.IsInRole(ApplicationRoles.Employee));

    private async Task<bool> EligibleAsync(Users user)
    {
        var roles = await users.GetRolesAsync(user);
        return user.IsSupplierAccount && roles.All(r => r == ApplicationRoles.Supplier);
    }

    public async Task<bool> IsApprovedAsync(string userId)
    {
        var user = await users.FindByIdAsync(userId);
        return user != null && await EligibleAsync(user) && await users.IsInRoleAsync(user, ApplicationRoles.Supplier)
            && await db.Suppliers.AnyAsync(s => !s.IsDeleted && s.ApplicationUserId == userId);
    }

    private async Task<Models.Entities.Supplier?> CurrentAsync()
    {
        if (!currentUser.IsAuthenticated || string.IsNullOrEmpty(currentUser.UserId)
            || !currentUser.IsInRole(ApplicationRoles.Supplier) || !await IsApprovedAsync(currentUser.UserId)) return null;
        return await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(s => !s.IsDeleted && s.ApplicationUserId == currentUser.UserId);
    }

    public async Task<SupplierAccessModel?> AccountsAsync()
    {
        if (!IsStaff) return null;
        var query = db.Users.AsNoTracking().Where(u => u.IsSupplierAccount
            && !db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name != ApplicationRoles.Supplier)));
        var q = pagination?.Value("q").ToLower() ?? "";
        if (q != "") query = query.Where(u => (u.FullName + " " + u.Email).ToLower().Contains(q));
        if (pagination != null) query = await pagination.ApplyAsync(query.OrderByDescending(u => u.PortalAccessRequestedAt).ThenBy(u => u.Id));
        var accounts = await query.OrderByDescending(u => u.PortalAccessRequestedAt).ThenBy(u => u.Id).Select(u => new SupplierAccessAccount(
            u.Id, u.FullName, u.Email ?? "", u.PortalAccessRequestedAt,
            db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == ApplicationRoles.Supplier))
                ? db.Suppliers.Any(s => !s.IsDeleted && s.ApplicationUserId == u.Id) ? "Approved" : "Pending" : "Rejected",
            db.Suppliers.Where(s => s.ApplicationUserId == u.Id).Select(s => (int?)s.Id).SingleOrDefault())).ToListAsync();
        var options = await db.Suppliers.AsNoTracking().Where(s => !s.IsDeleted && s.ApplicationUserId == null)
            .OrderBy(s => s.Name).Select(s => new SupplierAccessOption(s.Id, s.Name, s.Email)).ToListAsync();
        return new(accounts, options);
    }

    public async Task<int> PendingAccountCountAsync(CancellationToken cancellationToken = default)
    {
        if (!IsStaff) return 0;
        return await db.Users.AsNoTracking().CountAsync(u => u.IsSupplierAccount
            && !db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name != ApplicationRoles.Supplier))
            && db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == ApplicationRoles.Supplier))
            && !db.Suppliers.Any(s => !s.IsDeleted && s.ApplicationUserId == u.Id), cancellationToken);
    }

    // Same approval model as tenant access: staff link an existing record; revocation removes the role/link.
    public async Task<string?> DecideAsync(string userId, int? supplierId, bool approve)
    {
        if (!IsStaff) return "Only employees and administrators can review accounts.";
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var user = await users.FindByIdAsync(userId);
            if (user == null || !await EligibleAsync(user)) return "Select an eligible supplier account.";
            var linked = await db.Suppliers.SingleOrDefaultAsync(s => s.ApplicationUserId == user.Id);
            if (approve)
            {
                var supplier = await db.Suppliers.SingleOrDefaultAsync(s => s.Id == supplierId && !s.IsDeleted);
                if (supplier == null) return "Select an existing supplier / contractor.";
                if ((linked != null && linked.Id != supplier.Id) || (supplier.ApplicationUserId != null && supplier.ApplicationUserId != user.Id))
                    return "This supplier or account is already linked. Refresh and review the existing link.";
                if (!await users.IsInRoleAsync(user, ApplicationRoles.Supplier))
                {
                    var result = await users.AddToRoleAsync(user, ApplicationRoles.Supplier);
                    if (!result.Succeeded) return "Approval could not be saved.";
                }
                supplier.ApplicationUserId = user.Id;
            }
            else
            {
                if (linked != null) linked.ApplicationUserId = null;
                if (await users.IsInRoleAsync(user, ApplicationRoles.Supplier))
                {
                    var result = await users.RemoveFromRoleAsync(user, ApplicationRoles.Supplier);
                    if (!result.Succeeded) return "Rejection could not be saved.";
                }
            }
            await db.SaveChangesAsync();
            if (!(await users.UpdateSecurityStampAsync(user)).Succeeded) return "Account security could not be updated.";
            await transaction.CommitAsync();
            return null;
        }
        catch (DbUpdateException) { return "The link changed in another request. Refresh and try again."; }
    }

    private IQueryable<Models.Entities.Request> Jobs(int supplierId) => db.Requests.Where(r =>
        !r.IsDeleted && r.SupplierId == supplierId && (r.State != StateOfRequest.Rejected || r.CoverageType != null)
        && r.State != StateOfRequest.Submitted && r.State != StateOfRequest.UnderReview
        && (r.ProjectId == null || !r.Project.IsDeleted) && (r.UnitId == null || !r.Unit.IsDeleted));

    public async Task<SupplierPortalModel?> DashboardAsync(string section = "Overview")
    {
        var supplier = await CurrentAsync();
        if (supplier == null) return null;
        var now = DateTime.Today;
        var contractQuery = db.SupplierContracts.AsNoTracking().Where(c => c.SupplierId == supplier.Id && !c.IsDeleted && !c.Project.IsDeleted);
        var jobQuery = Jobs(supplier.Id).AsNoTracking();
        var completedCount = await RequestLifecycle.Filter(jobQuery, RequestLifecycleStatus.Completed).CountAsync();
        var progressCount = await RequestLifecycle.Filter(jobQuery, RequestLifecycleStatus.InProgress).CountAsync();
        var awaitingCount = await RequestLifecycle.Filter(jobQuery, RequestLifecycleStatus.AwaitingApproval).CountAsync();
        var newQuery = jobQuery.Where(r => r.PendingVerificationAt == null && (r.State == StateOfRequest.SupplierAssigned || r.State == StateOfRequest.Inspection));
        var newCount = await newQuery.CountAsync();
        var approvalQuery = RequestLifecycle.Filter(jobQuery, RequestLifecycleStatus.AwaitingApproval);
        var tenantCount = await approvalQuery.CountAsync(r => r.CoverageType == CoverageType.TenantPaid);
        var employeeCount = await approvalQuery.CountAsync(r => r.CoverageType == CoverageType.OwnerExtraCharge);
        var verificationCount = await RequestLifecycle.Filter(jobQuery, RequestLifecycleStatus.AwaitingVerification).CountAsync();
        var filter = pagination?.Value("filter") ?? "all";
        if (filter is not ("new" or "waiting" or "progress" or "verification" or "tenant" or "employee")) filter = "all";
        if (section == "Completed Jobs") jobQuery = RequestLifecycle.Filter(jobQuery, RequestLifecycleStatus.Completed);
        else jobQuery = jobQuery.Where(r => r.PendingVerificationAt != null || (r.State != StateOfRequest.completed && r.State != StateOfRequest.CompletedNotPaid));
        if (section is "Overview" or "Complaints / Jobs") jobQuery = filter switch
        {
            "new" => newQuery,
            "waiting" => approvalQuery,
            "tenant" => approvalQuery.Where(r => r.CoverageType == CoverageType.TenantPaid),
            "employee" => approvalQuery.Where(r => r.CoverageType == CoverageType.OwnerExtraCharge),
            "progress" => RequestLifecycle.Filter(jobQuery, RequestLifecycleStatus.InProgress),
            "verification" => RequestLifecycle.Filter(jobQuery, RequestLifecycleStatus.AwaitingVerification),
            _ => jobQuery
        };
        if (pagination != null && section == "My Contract") contractQuery = await pagination.ApplyAsync(contractQuery.OrderByDescending(c => c.StartDate).ThenByDescending(c => c.Id));
        else contractQuery = contractQuery.OrderByDescending(c => c.StartDate).ThenByDescending(c => c.Id).Take(5);
        if (pagination != null && section is "Complaints / Jobs" or "Completed Jobs") jobQuery = await pagination.ApplyAsync(jobQuery.OrderByDescending(r => r.Priority).ThenByDescending(r => r.Date).ThenByDescending(r => r.Id));
        else jobQuery = jobQuery.OrderByDescending(r => r.PendingVerificationAt == null &&
            (r.State == StateOfRequest.SupplierAssigned || r.State == StateOfRequest.Inspection || r.State == StateOfRequest.Approved || r.State == StateOfRequest.inprogress || r.State == StateOfRequest.PaidNotCompleted))
            .ThenByDescending(r => r.Priority).ThenByDescending(r => r.Date).ThenByDescending(r => r.Id).Take(5);
        var contracts = await contractQuery.Select(c => new SupplierPortalContract(c.Id, c.Project.Name, c.StartDate, c.EndDate, c.Amount,
            c.IsClosed ? "Closed" : c.StartDate > now ? "Upcoming" : c.EndDate < now ? "Expired" : "Active")).ToListAsync();
        var jobs = await jobQuery.Include(r => r.RequiredGoods).Include(r => r.TypeOfService).Include(r => r.Project).Include(r => r.Unit).Include(r => r.Tenant).ToListAsync();
        var jobIds = jobs.Select(r => r.Id).ToArray();
        var entries = await db.SupplierJobEntries.AsNoTracking().Where(e => e.SupplierId == supplier.Id && jobIds.Contains(e.RequestId))
            .OrderBy(e => e.RecordedAt).ThenBy(e => e.Id).ToListAsync();
        return new(supplier.Name, contracts, jobs.Select(r => Map(r, entries.Where(e => e.RequestId == r.Id))).ToList())
        { Filter = filter, TenantApprovalCount = tenantCount, EmployeeApprovalCount = employeeCount, VerificationCount = verificationCount, CompletedCount = completedCount, UnderActionCount = progressCount, WaitingApprovalCount = awaitingCount, NewCount = newCount };
    }

    public async Task<SupplierPortalJob?> JobAsync(int id)
    {
        var supplier = await CurrentAsync();
        if (supplier == null) return null;
        var job = await Jobs(supplier.Id).AsTracking().Include(r => r.RequiredGoods).Include(r => r.TypeOfService).Include(r => r.Project).Include(r => r.Unit).Include(r => r.Tenant).SingleOrDefaultAsync(r => r.Id == id);
        if (job == null) return null;
        if (job.CoverageType != null && job.SupplierViewedAt == null && RequestLifecycle.Resolve(job) != RequestLifecycleStatus.Completed)
        {
            job.SupplierViewedAt = DateTime.UtcNow;
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); return await JobAsync(id); }
        }
        var entries = await db.SupplierJobEntries.AsNoTracking().Where(e => e.RequestId == id && e.SupplierId == supplier.Id)
            .OrderBy(e => e.RecordedAt).ThenBy(e => e.Id).ToListAsync();
        return Map(job, entries) with { AvailableGoods = await db.SupplierGoods.AsNoTracking().Where(g => g.SupplierId == supplier.Id && g.IsActive && g.TypeOfServiceId == job.TypeOfServiceId).OrderBy(g => g.Name).ToListAsync(), Decisions = await db.RequestVerificationDecisions.AsNoTracking().Where(d => d.RequestId == id)
            .OrderBy(d => d.Id).ToListAsync() };
    }

    private static SupplierPortalJob Map(Models.Entities.Request r, IEnumerable<SupplierJobEntry> history)
    {
        var entries = history.ToList();
        var presentation = RequestLifecycle.Present(r.State, r.PendingVerificationAt, r.CoverageType);
        return new(r.Id, r.Project?.Name ?? "—", r.Unit?.Name ?? "Whole building", r.Date, r.Description, presentation.Label,
            !string.IsNullOrEmpty(r.AttachmentKey), entries.Select(e => new SupplierPortalEntry(e.Id, e.RecordedAt, e.ActionsTaken, e.SpareParts,
                e.Cost, e.InvoiceKey != null, e.PhotoKey != null, e.Completed, e.IsVerificationSubmission)).ToList())
            { ServiceTypeId = r.TypeOfServiceId, RequiredGoods = r.RequiredGoods, Issue = r.TypeOfService?.Name ?? "Maintenance request", TenantName = r.Tenant == null ? "Not recorded" : r.Tenant.FirstName + " " + r.Tenant.LastName, Priority = r.Priority, PhotoCount = r.PhotoKeys.Count, Coverage = r.CoverageType, QuotationAmount = r.QuotationAmount, CostApproved = r.CostApprovedAt != null, Version = r.Version, Lifecycle = presentation.Lifecycle, BadgeClass = presentation.BadgeClass };
    }

    public async Task<string?> UpdateAsync(int id, SupplierJobUpdate model)
    {
        var result = await (workflow ?? throw new InvalidOperationException("Request workflow service is required.")).RecordSupplierWorkAsync(id, model);
        return result.Succeeded ? null : result.Error ?? "Job not found.";
    }
    public async Task<string?> StartAsync(int id, Guid version)
    {
        var result = await (workflow ?? throw new InvalidOperationException("Request workflow service is required.")).StartSupplierWorkAsync(id, version);
        return result.Succeeded ? null : result.Error ?? "Job not found.";
    }

    public async Task<StoredFile?> AttachmentAsync(int id, int? entryId, bool invoice)
    {
        var supplier = await CurrentAsync();
        if (supplier == null) return null;
        var job = await Jobs(supplier.Id).AsNoTracking().SingleOrDefaultAsync(r => r.Id == id);
        if (job == null) return null;
        var key = job.AttachmentKey;
        if (entryId.HasValue)
        {
            var entry = await db.SupplierJobEntries.AsNoTracking().SingleOrDefaultAsync(e => e.Id == entryId && e.RequestId == id && e.SupplierId == supplier.Id);
            key = invoice ? entry?.InvoiceKey : entry?.PhotoKey;
        }
        return key == null ? null : files.OpenRead(key);
    }
}
