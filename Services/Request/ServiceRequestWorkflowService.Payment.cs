using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Request;
using Microsoft.EntityFrameworkCore;
namespace HossamFullAuth.Services.Request;
public sealed partial class ServiceRequestWorkflowService
{
    public async Task<HossamFullAuth.Services.FileStorage.StoredFile?> OpenPhotoAsync(int id, int index, CancellationToken ct = default)
    {
        Models.Entities.Request? request;
        if (IsStaff) request = await GetRequestForDecisionAsync(id, ct);
        else if (currentUser.IsInRole(HossamFullAuth.Security.ApplicationRoles.Supplier)) request = await SupplierRequestAsync(id, ct);
        else
        {
            var scoped = await GetCurrentTenantRequestsAsync(ct);
            request = scoped == null ? null : await scoped.SingleOrDefaultAsync(r => r.Id == id, ct);
        }
        return request == null || index < 0 || index >= request.PhotoKeys.Count ? null : fileStorage.OpenRead(request.PhotoKeys[index]);
    }
    public async Task<RequestWorkflowResult> QuoteAsync(int id, Guid version, decimal amount, string description, CancellationToken ct = default, CoverageType? coverage = null, IFormFile? quotation = null, IReadOnlyList<HossamFullAuth.ViewModels.SupplierPortal.RequiredGoodInput>? goods = null)
    {
        var request = await SupplierRequestAsync(id, ct);
        if (request == null) return RequestWorkflowResult.Missing();
        var guard = CheckVersion(request, version);
        if (guard != null) return guard;
        if (request.QuotationAmount != null || request.SupplierReviewedAt != null || request.CompletedDate != null
            || request.State is not (StateOfRequest.SupplierAssigned or StateOfRequest.Inspection)
            || amount < 0 || amount > 999999999.99m || decimal.Round(amount, 2) != amount
            || string.IsNullOrWhiteSpace(description) || description.Length > 2000)
            return RequestWorkflowResult.Failure("Review the assigned request once with a valid estimated cost and description.");
        if (!coverage.HasValue || !Enum.IsDefined(coverage.Value))
            return RequestWorkflowResult.Failure("Select exactly one payment responsibility.");
        var selectedGoods = (goods ?? []).Where(g => g.Selected).ToList();
        if (selectedGoods.Count > 50 || selectedGoods.Any(g => g.Quantity < 1 || g.Quantity > 10000)
            || selectedGoods.Select(g => g.GoodId).Distinct().Count() != selectedGoods.Count)
            return RequestWorkflowResult.Failure("Select up to 50 distinct goods with quantities from 1 to 10,000.");
        var ids = selectedGoods.Select(g => g.GoodId).ToArray();
        var catalog = await context.SupplierGoods.AsNoTracking().Where(g => ids.Contains(g.Id) && g.SupplierId == request.SupplierId
            && g.TypeOfServiceId == request.TypeOfServiceId && g.IsActive && !g.TypeOfService.IsDeleted).ToListAsync(ct);
        if (catalog.Count != selectedGoods.Count)
            return RequestWorkflowResult.Failure("Select active goods belonging to your catalog and this request's service type.");
        var selected = coverage.Value;
        var previousState = request.State;
        request.CoverageType = selected;
        string? key = null;
        try { if (quotation != null) key = fileStorage.Save(quotation, "service-requests"); }
        catch (HossamFullAuth.Services.FileStorage.FileValidationException ex) { context.ChangeTracker.Clear(); return RequestWorkflowResult.Failure(ex.Message); }
        if (key != null) request.QuotationAttachmentKey = key;
        foreach (var item in selectedGoods)
        {
            var good = catalog.Single(g => g.Id == item.GoodId);
            context.RequestGoods.Add(new() { Request = request, SupplierGoodId = good.Id, Name = good.Name,
                EstimatedPrice = good.EstimatedPrice, Quantity = item.Quantity });
        }
        request.QuotationAmount = amount; request.QuotationDescription = description.Trim();
        request.SupplierReviewedAt = DateTime.UtcNow;
        request.SupplierViewedAt ??= request.SupplierReviewedAt;
        request.CostApprovedAt = selected == CoverageType.IncludedInContract ? request.SupplierReviewedAt : null;
        request.CostApprovedBy = selected == CoverageType.IncludedInContract ? "Auto-approved" : null;
        request.State = selected == CoverageType.IncludedInContract ? StateOfRequest.Approved : StateOfRequest.AwaitingApproval;
        context.RequestEvents.Add(new HossamFullAuth.Models.Entities.RequestEvent { Request = request, UserId = currentUser.UserId!,
            OccurredAt = DateTime.UtcNow, Action = "Supplier reviewed / Payment responsibility selected", Text = $"{RequestLifecycle.PaymentLabel(selected)}: {amount:0.00} — {description.Trim()}",
            AttachmentKey = key, SupplierId = request.SupplierId, PreviousStatus = previousState, NewStatus = request.State });
        var result = await SaveTransitionAsync(ct);
        if (!result.Succeeded && key != null) fileStorage.Delete(key);
        return result;
    }
    public async Task<RequestWorkflowResult> ApproveCostAsync(int id, Guid version, CancellationToken ct = default)
    {
        var request = await GetRequestForDecisionAsync(id, ct);
        if (request == null) return RequestWorkflowResult.Missing();
        if (request.CoverageType == CoverageType.TenantPaid)
        {
            var tenant = await currentTenantService.GetCurrentTenantAsync(ct);
            if (tenant == null || tenant.Id != request.TenantId || request.CreatedByUser != currentUser.UserId)
                return RequestWorkflowResult.Missing();
        }
        else
        {
            var reviewer = ValidateReviewer(request);
            if (reviewer != null) return reviewer;
        }
        var guard = CheckVersion(request, version);
        if (guard != null) return guard;
        if (request.State != StateOfRequest.AwaitingApproval || request.QuotationAmount == null || request.CostApprovedAt != null
            || request.CoverageType is not (CoverageType.TenantPaid or CoverageType.OwnerExtraCharge))
            return RequestWorkflowResult.Failure("There is no quotation awaiting approval.");
        request.CostApprovedAt = DateTime.UtcNow; request.CostApprovedBy = currentUser.UserId;
        request.State = StateOfRequest.Approved;
        return await SaveTransitionAsync(ct);
    }
    public Task<RequestWorkflowResult> SuperviseAsync(int id, Guid version, int categoryId, CoverageType coverage, string? notes, CancellationToken ct = default)
    => Task.FromResult(RequestWorkflowResult.Failure("This operation has been retired. Use supplier review, cost approval, start work and completion."));
}
