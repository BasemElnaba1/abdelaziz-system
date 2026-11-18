using System.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.SupplierPortal;
using Microsoft.EntityFrameworkCore;
namespace HossamFullAuth.Services.Request;

public sealed partial class ServiceRequestWorkflowService
{
    private bool IsStaff => currentUser.IsAuthenticated && (currentUser.IsInRole(ApplicationRoles.Admin) || currentUser.IsInRole(ApplicationRoles.Employee));
    private RequestWorkflowResult? CheckVersion(Models.Entities.Request request, Guid? version)
    {
        if (version == null || version == Guid.Empty || version != request.Version)
            return RequestWorkflowResult.Failure("This request changed or the form expired. Refresh and try again.");
        context.Entry(request).Property(r => r.Version).OriginalValue = version.Value;
        return null;
    }
    private async Task<RequestWorkflowResult> SaveTransitionAsync(CancellationToken ct)
    {
        try { await context.SaveChangesAsync(ct); return RequestWorkflowResult.Success(); }
        catch (DbUpdateConcurrencyException) { context.ChangeTracker.Clear(); return RequestWorkflowResult.Failure("This request changed. Refresh and try again."); }
    }
    private async Task<Models.Entities.Request?> SupplierRequestAsync(int id, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.IsInRole(ApplicationRoles.Supplier)) return null;
        var suppliers = SupplierRequestEligibility.Approved(context).Where(s => s.ApplicationUserId == currentUser.UserId);
        return await context.Requests.SingleOrDefaultAsync(r => r.Id == id && !r.IsDeleted
            && suppliers.Any(s => s.Id == r.SupplierId)
            && (r.ProjectId == null || !r.Project.IsDeleted) && (r.UnitId == null || !r.Unit.IsDeleted), ct);
    }
    public async Task<RequestWorkflowResult> StartSupplierWorkAsync(int id, Guid version, CancellationToken ct = default)
    {
        var request = await SupplierRequestAsync(id, ct);
        if (request == null) return RequestWorkflowResult.Missing();
        var guard = CheckVersion(request, version);
        if (guard != null) return guard;
        if (request.State != StateOfRequest.Approved || request.QuotationAmount == null
            || request.CostApprovedAt == null || request.WorkStartedAt != null || request.CompletedDate != null)
            return RequestWorkflowResult.Failure("Supplier review and required cost approval must be completed before starting work.");
        request.WorkStartedAt = DateTime.UtcNow;
        request.State = StateOfRequest.inprogress;
        return await SaveTransitionAsync(ct);
    }
    public async Task<RequestWorkflowResult> RecordSupplierWorkAsync(int id, SupplierJobUpdate model, CancellationToken ct = default)
    {
        if (!model.Complete || model.SubmitForVerification || model.Cost != 0 || model.Invoice != null || model.BeforePhoto != null)
            return RequestWorkflowResult.Failure("Use the single completion submission with a caption and completion photos.");
        var caption = model.ActionsTaken?.Trim();
        var photos = model.Photos.ToList();
        if (model.Photo != null) photos.Add(model.Photo);
        if (string.IsNullOrWhiteSpace(caption) || caption.Length > 2000 || photos.Count is < 1 or > 10 || photos.Any(p => p.Length <= 0))
            return RequestWorkflowResult.Failure("Provide a completion caption and 1 to 10 JPG or PNG photos.");
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var request = await SupplierRequestAsync(id, ct);
        if (request == null) return RequestWorkflowResult.Missing();
        var guard = CheckVersion(request, model.Version);
        if (guard != null) return guard;
        if (request.State != StateOfRequest.inprogress || request.WorkStartedAt == null || request.CostApprovedAt == null
            || request.CompletedAt != null || request.CompletedDate != null
            || await context.SupplierJobEntries.AnyAsync(e => e.RequestId == id && e.Completed, ct))
            return RequestWorkflowResult.Failure("Only started work can be completed, and completion can be submitted only once.");
        var keys = new List<string>();
        try
        {
            foreach (var photo in photos) keys.Add(SaveWorkImage(photo)!);
            var now = DateTime.UtcNow;
            foreach (var key in keys)
                context.SupplierJobEntries.Add(new SupplierJobEntry { RequestId = id, SupplierId = request.SupplierId!.Value,
                    RecordedAt = now, ActionsTaken = caption, SpareParts = "", Cost = 0,
                    PhotoKey = key, Completed = true });
            request.CompletedAt = now;
            request.CompletedDate = now;
            request.PendingVerificationAt = null;
            request.State = StateOfRequest.completed;
            // The approved full cost includes goods and labor. Save it atomically with completion.
            if (request.CoverageType == CoverageType.OwnerExtraCharge && request.QuotationAmount.HasValue
                && !await context.Expenses.AnyAsync(e => e.RequestId == id && !e.IsDeleted, ct))
            {
                context.Expenses.Add(new Models.Entities.Expenses
                {
                    RequestId = id, Amount = request.QuotationAmount.Value, Date = now.Date,
                    Description = request.QuotationDescription ?? "Completed supplier work",
                    ReceiptAtt = "", ApprovalAtt = "", IsDone = false,
                    RequiresBankAccountTransaction = false
                });
                request.NOOfPayment = Math.Max(1, request.NOOfPayment);
            }
            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return RequestWorkflowResult.Success();
        }
        catch (Exception ex) when (ex is FileValidationException or IOException or DbUpdateException)
        {
            await transaction.RollbackAsync(ct);
            context.ChangeTracker.Clear();
            foreach (var key in keys) fileStorage.Delete(key);
            return RequestWorkflowResult.Failure(ex is FileValidationException ? ex.Message : "The request changed or completion could not be saved. Refresh and try again.");
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            context.ChangeTracker.Clear();
            foreach (var key in keys) fileStorage.Delete(key);
            throw;
        }
    }
    private string? SaveWorkImage(IFormFile? image)
    {
        if (image == null) return null;
        if (Path.GetExtension(image.FileName).ToLowerInvariant() is not ".jpg" and not ".jpeg" and not ".png")
            throw new FileValidationException("Upload a JPG or PNG image.");
        return fileStorage.Save(image, "supplier-jobs");
    }
    public Task<RequestWorkflowResult> VerifySupplierWorkAsync(int id, Guid version, bool confirm, string? reason, CancellationToken ct = default)
    => Task.FromResult(RequestWorkflowResult.Failure("This operation has been retired. Use supplier review, cost approval, start work and completion."));
    public async Task<StoredFile?> OpenEmployeeWorkAttachmentAsync(int requestId, int entryId, bool invoice, CancellationToken ct = default)
    {
        if (!IsStaff) return null;
        var entry = await context.SupplierJobEntries.AsNoTracking().SingleOrDefaultAsync(e => e.Id == entryId && e.RequestId == requestId && !e.Request.IsDeleted, ct);
        var key = invoice ? entry?.InvoiceKey : entry?.PhotoKey;
        return key == null ? null : fileStorage.OpenRead(key);
    }
}
