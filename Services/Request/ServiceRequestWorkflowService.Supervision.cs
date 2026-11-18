using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.ViewModels.Request;
using Microsoft.EntityFrameworkCore;
namespace HossamFullAuth.Services.Request;

public sealed partial class ServiceRequestWorkflowService
{
    private async Task<Models.Entities.Request?> AuthorizedRequestAsync(int id, CancellationToken ct)
    {
        if (IsStaff) return await GetRequestForDecisionAsync(id, ct);
        if (currentUser.IsInRole(ApplicationRoles.Supplier)) return await SupplierRequestAsync(id, ct);
        var query = await GetCurrentTenantRequestsAsync(ct);
        return query == null ? null : await query.AsTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
    }

    public async Task<IReadOnlyList<RequestEvent>?> EventsAsync(int id, CancellationToken ct = default)
    {
        var request = await AuthorizedRequestAsync(id, ct);
        if (request == null) return null;
        var supplier = currentUser.IsInRole(ApplicationRoles.Supplier);
        var hideCompanyQuotation = !IsStaff && !supplier && request.CoverageType == CoverageType.OwnerExtraCharge;
        return await context.RequestEvents.AsNoTracking().Where(e => e.RequestId == id && (IsStaff || !e.Internal)
            && (!supplier || e.SupplierId == request.SupplierId)
            && (!hideCompanyQuotation || (e.Action != "Supplier reviewed / Payment responsibility selected"
                && (e.AttachmentKey == null || e.AttachmentKey != request.QuotationAttachmentKey)))).OrderBy(e => e.Id).ToListAsync(ct);
    }

    public async Task<RequestWorkflowResult> MessageAsync(int id, Guid version, string text, bool internalOnly, IFormFile? attachment, CancellationToken ct = default)
    {
        var request = await AuthorizedRequestAsync(id, ct);
        if (request == null || (internalOnly && !IsStaff)) return RequestWorkflowResult.Missing();
        var guard = CheckVersion(request, version);
        if (guard != null) return guard;
        if (string.IsNullOrWhiteSpace(text) || text.Length > 2000) return RequestWorkflowResult.Failure("Enter a message up to 2000 characters.");
        string? key = null;
        try
        {
            if (attachment != null) key = fileStorage.Save(attachment, "service-requests");
            context.RequestEvents.Add(new RequestEvent { Request = request, UserId = currentUser.UserId!, OccurredAt = DateTime.UtcNow,
                Action = internalOnly ? "Internal note" : "Ticket message", Text = text.Trim(), Internal = internalOnly,
                AttachmentKey = key, SupplierId = request.SupplierId, PreviousStatus = request.State, NewStatus = request.State });
            context.Entry(request).Property(r => r.Version).IsModified = true;
            var result = await SaveTransitionAsync(ct);
            if (!result.Succeeded && key != null) fileStorage.Delete(key);
            return result;
        }
        catch (Exception ex) when (ex is HossamFullAuth.Services.FileStorage.FileValidationException or IOException or DbUpdateException)
        { context.ChangeTracker.Clear(); if (key != null) fileStorage.Delete(key); return RequestWorkflowResult.Failure("The message or attachment could not be saved."); }
    }

    public async Task<HossamFullAuth.Services.FileStorage.StoredFile?> EventAttachmentAsync(int id, int eventId, CancellationToken ct = default)
    {
        var events = await EventsAsync(id, ct);
        var key = events?.SingleOrDefault(e => e.Id == eventId)?.AttachmentKey;
        return key == null ? null : fileStorage.OpenRead(key);
    }

    public Task<RequestWorkflowResult> ChangePriorityAsync(int id, Guid version, RequestPriority priority, CancellationToken ct = default)
    => Task.FromResult(RequestWorkflowResult.Failure("This operation has been retired. Use supplier review, cost approval, start work and completion."));

    public Task<RequestWorkflowResult> ReopenAsync(int id, Guid version, string reason, CancellationToken ct = default)
    => Task.FromResult(RequestWorkflowResult.Failure("This operation has been retired. Use supplier review, cost approval, start work and completion."));

    public Task<RequestWorkflowResult> RejectCostAsync(int id, Guid version, string reason, CancellationToken ct = default)
    => Task.FromResult(RequestWorkflowResult.Failure("This operation has been retired. Use supplier review, cost approval, start work and completion."));

}
