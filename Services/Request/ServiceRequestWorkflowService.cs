using System.Diagnostics;
using HossamFullAuth.Services.Email;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.Tenant;
using HossamFullAuth.ViewModels.Request;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Request;

public sealed partial class ServiceRequestWorkflowService(
    AppDbContext context,
    ICurrentTenantService currentTenantService,
    ICurrentUser currentUser,
    IFileStorageService fileStorage,
    ILogger<ServiceRequestWorkflowService> logger,
    HossamFullAuth.Services.Pagination.ListPagination? pagination = null, IMaintenanceRoutingService? routing = null, MaintenanceNotificationQueue? notificationQueue = null, MaintenanceNotificationSignal? notificationSignal = null) : IServiceRequestWorkflowService
{
    private const string AttachmentCategory = "service-requests";

    public async Task<TenantRequestCreateContext?> GetCreateContextAsync(
        CancellationToken cancellationToken = default)
    {
        var tenant = await currentTenantService.GetCurrentTenantAsync(cancellationToken);
        if (tenant == null)
            return null;

        var unit = await ResolveSingleActiveUnitAsync(tenant.Id, cancellationToken);
        if (unit == null)
            return new TenantRequestCreateContext(string.Empty, await GetServiceTypesAsync(cancellationToken));

        return new TenantRequestCreateContext(unit.Name, await GetServiceTypesAsync(cancellationToken));
    }

    public async Task<ServiceRequestCreateResult> CreateForCurrentTenantAsync(
        int serviceTypeId,
        string description,
        IFormFile? attachment,
        CancellationToken cancellationToken = default, IReadOnlyList<IFormFile>? photos = null)
    {
        var tenant = await currentTenantService.GetCurrentTenantAsync(cancellationToken);
        if (tenant == null)
            return ServiceRequestCreateResult.Denied(ICurrentTenantService.UnlinkedAccountMessage);

        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var unit = await ResolveSingleActiveUnitAsync(tenant.Id, cancellationToken);
        if (unit == null)
        {
            return ServiceRequestCreateResult.Failure(
                "A single active unit could not be resolved from your current contract. Please contact management.");
        }

        var serviceType = await context.TypeOfServices
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == serviceTypeId && !item.IsDeleted, cancellationToken);
        if (serviceType == null)
            return ServiceRequestCreateResult.Failure("Select a valid service type.");

        var normalizedDescription = description?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedDescription) || normalizedDescription.Length is < 5 or > 2000)
            return ServiceRequestCreateResult.Failure("Describe the problem using 5 to 2000 characters.");

        var priority = serviceType.IsUrgent ? RequestPriority.Urgent : RequestPriority.Normal;
        if ((photos?.Count ?? 0) > 8) return ServiceRequestCreateResult.Failure("Upload at most eight photos.");
        var photoKeys = new List<string>();
        string? attachmentKey = null;
        var committed = false;
        try
        {
            var stage = Stopwatch.StartNew();
            if (attachment is { Length: > 0 })
                attachmentKey = fileStorage.Save(attachment, AttachmentCategory);

            foreach (var photo in photos ?? []) photoKeys.Add(SaveWorkImage(photo)!);
            logger.LogInformation("Maintenance submission upload/storage took {ElapsedMs} ms", stage.ElapsedMilliseconds);
            var request = new Models.Entities.Request
            {
                Date = DateTime.UtcNow, Priority = priority,
                Description = normalizedDescription,
                NOOfPayment = 0,
                SupplierId = null,
                Type = "unit",
                ProjectId = unit.ProjectId,
                UnitId = unit.Id,
                TenantId = tenant.Id,
                Amount = 0,
                TypeOfServiceId = serviceType.Id,
                State = StateOfRequest.Submitted,
                PhotoKeys = photoKeys, AttachmentKey = attachmentKey
            };
            request.ContractId = await context.Contracts.Where(c => !c.IsDeleted && c.TenantId == tenant.Id
                && c.ContractState == ContractState.New && c.StartDate.Date <= DateTime.Today && c.EndDate.Date >= DateTime.Today
                && (c.UnitId == unit.Id || context.MultiUnits.Any(m => !m.IsDeleted && m.ContractId == c.Id && m.UnitId == unit.Id)))
                .Select(c => (int?)c.Id).SingleAsync(cancellationToken);
            stage.Restart();
            await (routing ?? new MaintenanceRoutingService(context)).RouteAsync(request, cancellationToken);
            logger.LogInformation("Maintenance submission routing took {ElapsedMs} ms", stage.ElapsedMilliseconds);
            context.Requests.Add(request);
            stage.Restart();
            await context.SaveChangesAsync(cancellationToken);
            var saveMs = stage.ElapsedMilliseconds;
            stage.Restart();
            await (notificationQueue ?? new MaintenanceNotificationQueue(context)).StageAsync(request, cancellationToken);
            var queueMs = stage.ElapsedMilliseconds;
            stage.Restart();
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;
            logger.LogInformation("Maintenance request {RequestId} DB save/commit took {ElapsedMs} ms", request.Id, saveMs + stage.ElapsedMilliseconds);
            // The durable queue is now committed. Waking the worker performs no email/network I/O.
            try { notificationSignal?.Wake(); }
            catch (ObjectDisposedException) { /* Shutdown: the next worker recovers committed jobs by polling. */ }
            logger.LogInformation("Maintenance request {RequestId} notification queueing took {ElapsedMs} ms", request.Id, queueMs);
            return ServiceRequestCreateResult.Success(request.Id);
        }
        catch (FileValidationException exception)
        {
            if (!committed) { foreach (var key in photoKeys) fileStorage.Delete(key);
                if (attachmentKey != null) fileStorage.Delete(attachmentKey); }
            return ServiceRequestCreateResult.Failure(exception.Message);
        }
        catch (Exception exception)
        {
            if (!committed) { foreach (var key in photoKeys) fileStorage.Delete(key);
                if (!string.IsNullOrWhiteSpace(attachmentKey)) fileStorage.Delete(attachmentKey); }
            logger.LogError(exception,
                "Tenant service request creation failed for tenant {TenantId}.", tenant.Id);
            throw;
        }
    }

    public async Task<TenantRequestSummary?> GetCurrentTenantRequestSummaryAsync(CancellationToken cancellationToken = default)
    {
        var scoped = await GetCurrentTenantRequestsAsync(cancellationToken);
        if (scoped == null) return null;
        var total = await scoped.CountAsync(cancellationToken);
        var completed = await RequestLifecycle.Filter(scoped, RequestLifecycleStatus.Completed).CountAsync(cancellationToken);
        var declined = await RequestLifecycle.Filter(scoped, RequestLifecycleStatus.Rejected).CountAsync(cancellationToken);
        var waiting = await RequestLifecycle.Filter(scoped, RequestLifecycleStatus.AwaitingApproval).CountAsync(cancellationToken)
            + await RequestLifecycle.Filter(scoped, RequestLifecycleStatus.AwaitingVerification).CountAsync(cancellationToken);
        return new(total - completed - declined, waiting, completed);
    }

    public async Task<IReadOnlyList<TenantRequestListItem>?> GetForCurrentTenantAsync(
        CancellationToken cancellationToken = default)
    {
        var scoped = await GetCurrentTenantRequestsAsync(cancellationToken);
        if (scoped == null)
            return null;

        scoped = FilterList(scoped);
        if (pagination != null) scoped = await pagination.ApplyAsync(scoped.OrderByDescending(item => item.Priority).ThenByDescending(item => item.Date).ThenByDescending(item => item.Id), cancellationToken);
        return await ProjectList(scoped.OrderByDescending(item => item.Priority).ThenByDescending(item => item.Date).ThenByDescending(item => item.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<TenantRequestListItem?> GetForCurrentTenantAsync(
        int requestId,
        CancellationToken cancellationToken = default)
    {
        var scoped = await GetCurrentTenantRequestsAsync(cancellationToken);
        return scoped == null
            ? null
            : await ProjectList(scoped.Where(item => item.Id == requestId))
                .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<StoredFile?> OpenCurrentTenantAttachmentAsync(
        int requestId,
        CancellationToken cancellationToken = default)
    {
        var scoped = await GetCurrentTenantRequestsAsync(cancellationToken);
        if (scoped == null)
            return null;

        var key = await scoped.Where(item => item.Id == requestId)
            .Select(item => item.AttachmentKey)
            .SingleOrDefaultAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(key) ? null : fileStorage.OpenRead(key);
    }

    public async Task<IReadOnlyList<StaffRequestQueueItem>> GetEmployeeQueueAsync(
        CancellationToken cancellationToken = default, bool paginate = true)
    {
        if (!IsStaff) return [];
        var query = FilterList(context.Requests.AsNoTracking().Where(item => !item.IsDeleted), includeGoods: true);
        var goodsSearch = pagination?.Value("goods").ToLower() ?? "";
        if (goodsSearch != "") query = query.Where(r => r.RequiredGoods.Any(g => g.Name.ToLower().Contains(goodsSearch)));
        if (paginate && pagination != null) query = await pagination.ApplyAsync(query.OrderByDescending(item => item.Priority).ThenBy(item => item.State == StateOfRequest.Unassigned || item.State == StateOfRequest.Submitted ? 0 : 1)
            .ThenByDescending(item => item.Date).ThenByDescending(item => item.Id), cancellationToken);
        return await query.OrderByDescending(item => item.Priority).ThenBy(item => item.State == StateOfRequest.Unassigned || item.State == StateOfRequest.Submitted ? 0 : 1)
            .ThenByDescending(item => item.Date).ThenByDescending(item => item.Id)
            .Select(item => new StaffRequestQueueItem(
                item.Id,
                item.UniqueColm,
                item.CreatedBy.FullName,
                context.Tenants
                    .Where(tenant => !tenant.IsDeleted
                                     && tenant.ApplicationUserId == item.CreatedByUser)
                    .Select(tenant => tenant.FirstName + " " + tenant.LastName)
                    .FirstOrDefault() ?? "Unlinked tenant",
                item.Project != null ? item.Project.Name : "—",
                item.Unit != null ? item.Unit.Name : "—",
                item.TypeOfService.Name,
                item.Date,
                item.State, item.PendingVerificationAt) { SupplierId = item.SupplierId, SupplierName = item.Supplier != null ? item.Supplier.Name : "Unassigned", RequiredGoods = item.RequiredGoods.ToList(), Coverage = item.CoverageType, Priority = item.Priority })
            .ToListAsync(cancellationToken);
    }

    private IQueryable<Models.Entities.Request> FilterList(IQueryable<Models.Entities.Request> query, bool includeGoods = false)
    {
        var q = pagination?.Value("q").ToLower() ?? "";
        if (q != "") query = query.Where(r => (r.UniqueColm + " " + r.Description + " " + r.TypeOfService.Name
            + " " + (r.Project == null ? "" : r.Project.Name) + " " + (r.Unit == null ? "" : r.Unit.Name)).ToLower().Contains(q)
            || includeGoods && (r.RequiredGoods.Any(g => g.Name.ToLower().Contains(q)) || r.Supplier != null && r.Supplier.Name.ToLower().Contains(q)));
        if (Enum.TryParse<RequestLifecycleStatus>(pagination?.Value("status"), true, out var lifecycle)) query = RequestLifecycle.Filter(query, lifecycle);
        else if (Enum.TryParse<StateOfRequest>(pagination?.Value("status"), out var status)) query = RequestLifecycle.Filter(query, RequestLifecycle.Resolve(status, null));
        return query;
    }

    public async Task<StaffRequestReviewViewModel?> GetEmployeeReviewAsync(
        int requestId,
        CancellationToken cancellationToken = default)
    {
        if (!IsStaff) return null;
        var request = await context.Requests.AsNoTracking()
            .Where(item => !item.IsDeleted && item.Id == requestId)
            .Select(item => new
            {
                item.Id,
                item.UniqueColm,
                item.Date,
                ServiceType = item.TypeOfService.Name,
                item.TypeOfServiceId,
                UserName = item.CreatedBy.FullName,
                TenantName = item.Tenant != null ? item.Tenant.FirstName + " " + item.Tenant.LastName : context.Tenants
                    .Where(tenant => !tenant.IsDeleted
                                     && tenant.ApplicationUserId == item.CreatedByUser)
                    .Select(tenant => tenant.FirstName + " " + tenant.LastName)
                    .FirstOrDefault() ?? "Unlinked tenant",
                PropertyName = item.Project != null ? item.Project.Name : "—",
                UnitName = item.Unit != null ? item.Unit.Name : "—",
                item.Description,
                item.SupplierReviewedAt, item.WorkStartedAt, item.CompletedAt, item.CostApprovedAt, item.CostApprovedBy, item.SupplierAssignedAt, item.SupplierViewedAt, item.Priority, item.PhotoKeys, item.CoverageType, item.QuotationAmount, item.QuotationDescription, item.InternalNotes, item.State, item.Version, item.PendingVerificationAt, item.VerifiedAt, item.ProjectId, item.UnitId,
                SupplierName = item.Supplier != null ? item.Supplier.Name : null,
                item.RejectionReason,
                item.CompletedDate,
                HasAttachment = item.AttachmentKey != null
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (request == null)
            return null;

        var suppliers = await (request.CoverageType == null ? SupplierRequestEligibility.ForRequest(context, request.TypeOfServiceId, request.ProjectId, request.UnitId, DateTime.Today) : SupplierRequestEligibility.ForRequest(context, request.TypeOfServiceId, request.ProjectId, request.UnitId, DateTime.Today, true))
            .OrderBy(s => s.Name).Select(s => new { SupplierId = s.Id, s.Name }).ToListAsync(cancellationToken);
        var history = await context.SupplierJobEntries.AsNoTracking().Where(e => e.RequestId == requestId).OrderBy(e => e.Id).ToListAsync(cancellationToken);
        var decisions = await context.RequestVerificationDecisions.AsNoTracking().Where(d => d.RequestId == requestId).OrderBy(d => d.Id).ToListAsync(cancellationToken);

        return new StaffRequestReviewViewModel
        {
            RequiredGoods = await context.RequestGoods.AsNoTracking().Where(g => g.RequestId == requestId).ToListAsync(cancellationToken), SupplierReviewedAt = request.SupplierReviewedAt, WorkStartedAt = request.WorkStartedAt, CompletedAt = request.CompletedAt, CostApprovedAt = request.CostApprovedAt, CostApprovedBy = request.CostApprovedBy == null || request.CoverageType == CoverageType.IncludedInContract ? request.CostApprovedBy : (await context.Users.Where(u => u.Id == request.CostApprovedBy).Select(u => u.FullName).SingleOrDefaultAsync(cancellationToken) ?? (request.CoverageType == CoverageType.TenantPaid ? "Tenant" : "Employee")), SupplierAssignedAt = request.SupplierAssignedAt, SupplierViewedAt = request.SupplierViewedAt, Priority = request.Priority, RequestId = request.Id, Version = request.Version, VerifiedAt = request.VerifiedAt, PendingVerificationAt = request.PendingVerificationAt,
            WorkHistory = history, VerificationDecisions = decisions,
            PhotoCount = request.PhotoKeys.Count, Coverage = request.CoverageType, QuotationAmount = request.QuotationAmount, QuotationDescription = request.QuotationDescription, InternalNotes = request.InternalNotes, CategoryId = request.TypeOfServiceId, Categories = await GetServiceTypesAsync(cancellationToken),
            Reference = request.UniqueColm,
            SubmittedDate = request.Date,
            ServiceType = request.ServiceType,
            UserName = request.UserName,
            TenantName = request.TenantName,
            PropertyName = request.PropertyName,
            UnitName = request.UnitName,
            Description = request.Description,
            Status = request.State,
            SupplierName = request.SupplierName,
            RejectionReason = request.RejectionReason,
            CompletedDate = request.CompletedDate,
            HasAttachment = request.HasAttachment,
            Suppliers = suppliers
                .Select(item => new SelectListItem(item.Name, item.SupplierId.ToString()))
                .ToList()
        };
    }

    public Task<RequestWorkflowResult> MoveUnderReviewAsync(
        int requestId,
        CancellationToken cancellationToken = default, Guid? version = null)
    => Task.FromResult(RequestWorkflowResult.Failure("This operation has been retired. Use supplier review, cost approval, start work and completion."));

    public Task<RequestWorkflowResult> ApproveAsync(
        int requestId,
        CancellationToken cancellationToken = default, Guid? version = null)
    => Task.FromResult(RequestWorkflowResult.Failure("This operation has been retired. Use supplier review, cost approval, start work and completion."));

    public Task<RequestWorkflowResult> RejectAsync(
        int requestId,
        string rejectionReason,
        CancellationToken cancellationToken = default, Guid? version = null)
    => Task.FromResult(RequestWorkflowResult.Failure("This operation has been retired. Use supplier review, cost approval, start work and completion."));

    public Task<RequestWorkflowResult> StartProgressAsync(int requestId, CancellationToken cancellationToken = default) =>
        Task.FromResult(RequestWorkflowResult.Failure("Assigned suppliers must start their own work."));
    public Task<RequestWorkflowResult> CompleteAsync(int requestId, CancellationToken cancellationToken = default) =>
        Task.FromResult(RequestWorkflowResult.Failure("Only the assigned supplier can submit completion photos and caption."));

    public Task<RequestWorkflowResult> AssignSupplierAsync(
        int requestId,
        int supplierId,
        CancellationToken cancellationToken = default, Guid? version = null)
    => Task.FromResult(RequestWorkflowResult.Failure("This operation has been retired. Use supplier review, cost approval, start work and completion."));

    public async Task<StoredFile?> OpenEmployeeAttachmentAsync(
        int requestId,
        CancellationToken cancellationToken = default)
    {
        if (!IsStaff) return null;
        var key = await context.Requests.AsNoTracking()
            .Where(item => !item.IsDeleted && item.Id == requestId)
            .Select(item => item.AttachmentKey)
            .SingleOrDefaultAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(key) ? null : fileStorage.OpenRead(key);
    }

    private async Task<IQueryable<Models.Entities.Request>?> GetCurrentTenantRequestsAsync(
        CancellationToken cancellationToken)
    {
        var tenant = await currentTenantService.GetCurrentTenantAsync(cancellationToken);
        if (tenant == null || string.IsNullOrWhiteSpace(currentUser.UserId))
            return null;

        var userId = currentUser.UserId;
        var primaryUnitIds = context.Contracts
            .Where(contract => !contract.IsDeleted && contract.TenantId == tenant.Id)
            .Select(contract => contract.UnitId);
        var additionalUnitIds = context.MultiUnits
            .Where(link => !link.IsDeleted
                           && !link.Contract.IsDeleted
                           && link.Contract.TenantId == tenant.Id)
            .Select(link => link.UnitId);
        var tenantUnitIds = primaryUnitIds.Concat(additionalUnitIds);

        return context.Requests.AsNoTracking()
            .Where(request => !request.IsDeleted
                              && request.CreatedByUser == userId
                              && request.UnitId.HasValue
                              && (request.TenantId == tenant.Id || (request.TenantId == null && tenantUnitIds.Contains(request.UnitId.Value))));
    }

    private Task<Models.Entities.Request?> GetRequestForDecisionAsync(
        int requestId,
        CancellationToken cancellationToken) =>
        context.Requests.SingleOrDefaultAsync(
            item => !item.IsDeleted && item.Id == requestId,
            cancellationToken);

    private RequestWorkflowResult? ValidateReviewer(Models.Entities.Request request)
    {
        if (!IsStaff) return RequestWorkflowResult.Failure("Only employees and administrators can review requests.");
        if (string.Equals(request.CreatedByUser, currentUser.UserId, StringComparison.Ordinal))
            return RequestWorkflowResult.Failure("You cannot review or decide your own request.");
        return null;
    }

    private RequestWorkflowResult? ValidateReviewerAndUnderReviewState(Models.Entities.Request request)
    {
        var guard = ValidateReviewer(request);
        if (guard != null)
            return guard;
        if (RequestLifecycle.Resolve(request) != RequestLifecycleStatus.UnderReview || request.SupplierId.HasValue)
            return RequestWorkflowResult.Failure("Only requests under review can be approved or rejected.");
        return null;
    }

    private async Task<HossamFullAuth.Models.Entities.Unit?> ResolveSingleActiveUnitAsync(
        int tenantId,
        CancellationToken cancellationToken)
    {
        var today = DateTime.Today;
        var activeContracts = context.Contracts
            .Where(contract => !contract.IsDeleted
                               && contract.TenantId == tenantId
                               && contract.ContractState == ContractState.New
                               && contract.StartDate.Date <= today
                               && contract.EndDate.Date >= today);
        if (await activeContracts.Take(2).CountAsync(cancellationToken) != 1) return null;
        var unitIds = await activeContracts.Select(contract => contract.UnitId)
            .Concat(context.MultiUnits
                .Where(link => !link.IsDeleted && activeContracts.Any(contract => contract.Id == link.ContractId))
                .Select(link => link.UnitId))
            .Distinct()
            .Take(2)
            .ToListAsync(cancellationToken);
        if (unitIds.Count != 1)
            return null;

        return await context.Units.AsNoTracking()
            .SingleOrDefaultAsync(unit => unit.Id == unitIds[0] && !unit.IsDeleted && !unit.Project.IsDeleted, cancellationToken);
    }

    private Task<List<SelectListItem>> GetServiceTypesAsync(CancellationToken cancellationToken) =>
        context.TypeOfServices.AsNoTracking()
            .Where(item => !item.IsDeleted)
            .OrderBy(item => item.Name)
            .Select(item => new SelectListItem(item.Name, item.Id.ToString()))
            .ToListAsync(cancellationToken);

    private static IQueryable<TenantRequestListItem> ProjectList(IQueryable<Models.Entities.Request> query) =>
        query.Select(item => new TenantRequestListItem(
            item.Id,
            item.UniqueColm,
            item.Date,
            item.TypeOfService.Name,
            item.Unit != null ? item.Unit.Name : "—",
            item.Description,
            item.State,
            item.Supplier != null ? item.Supplier.Name : null,
            item.AttachmentKey != null,
            item.RejectionReason,
            item.CompletedDate, item.PendingVerificationAt, item.VerifiedAt) { RequiredGoods = item.RequiredGoods.ToList(), Priority = item.Priority, PhotoCount = item.PhotoKeys.Count, Version = item.Version, Coverage = item.CoverageType,
                QuotationAmount = item.CoverageType == CoverageType.OwnerExtraCharge ? null : item.QuotationAmount,
                QuotationDescription = item.CoverageType == CoverageType.OwnerExtraCharge ? null : item.QuotationDescription });
}
