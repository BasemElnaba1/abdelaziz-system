using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.ViewModels.Request;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.Services.Request;

public interface IServiceRequestWorkflowService
{
    Task<IReadOnlyList<HossamFullAuth.Models.Entities.RequestEvent>?> EventsAsync(int id, CancellationToken ct = default);
    Task<RequestWorkflowResult> MessageAsync(int id, Guid version, string text, bool internalOnly, IFormFile? attachment, CancellationToken ct = default);
    Task<StoredFile?> EventAttachmentAsync(int id, int eventId, CancellationToken ct = default);
    Task<RequestWorkflowResult> ChangePriorityAsync(int id, Guid version, RequestPriority priority, CancellationToken ct = default);
    Task<RequestWorkflowResult> ReopenAsync(int id, Guid version, string reason, CancellationToken ct = default);
    Task<RequestWorkflowResult> RejectCostAsync(int id, Guid version, string reason, CancellationToken ct = default);

    Task<StoredFile?> OpenPhotoAsync(int id, int index, CancellationToken ct = default);
    Task<RequestWorkflowResult> QuoteAsync(int id, Guid version, decimal amount, string description, CancellationToken ct = default, CoverageType? coverage = null, IFormFile? quotation = null, IReadOnlyList<HossamFullAuth.ViewModels.SupplierPortal.RequiredGoodInput>? goods = null);
    Task<RequestWorkflowResult> ApproveCostAsync(int id, Guid version, CancellationToken ct = default);
    Task<RequestWorkflowResult> SuperviseAsync(int id, Guid version, int categoryId, HossamFullAuth.Models.Enums.CoverageType coverage, string? notes, CancellationToken ct = default);
    Task<TenantRequestCreateContext?> GetCreateContextAsync(CancellationToken cancellationToken = default);
    Task<ServiceRequestCreateResult> CreateForCurrentTenantAsync(
        int serviceTypeId,
        string description,
        IFormFile? attachment,
        CancellationToken cancellationToken = default, IReadOnlyList<IFormFile>? photos = null);
    Task<TenantRequestSummary?> GetCurrentTenantRequestSummaryAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TenantRequestListItem>?> GetForCurrentTenantAsync(
        CancellationToken cancellationToken = default);
    Task<TenantRequestListItem?> GetForCurrentTenantAsync(
        int requestId,
        CancellationToken cancellationToken = default);
    Task<StoredFile?> OpenCurrentTenantAttachmentAsync(
        int requestId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StaffRequestQueueItem>> GetEmployeeQueueAsync(
        CancellationToken cancellationToken = default, bool paginate = true);
    Task<StaffRequestReviewViewModel?> GetEmployeeReviewAsync(
        int requestId,
        CancellationToken cancellationToken = default);
    Task<RequestWorkflowResult> MoveUnderReviewAsync(
        int requestId,
        CancellationToken cancellationToken = default, Guid? version = null);
    Task<RequestWorkflowResult> ApproveAsync(
        int requestId,
        CancellationToken cancellationToken = default, Guid? version = null);
    Task<RequestWorkflowResult> RejectAsync(
        int requestId,
        string rejectionReason,
        CancellationToken cancellationToken = default, Guid? version = null);
    Task<RequestWorkflowResult> AssignSupplierAsync(
        int requestId,
        int supplierId,
        CancellationToken cancellationToken = default, Guid? version = null);
    Task<RequestWorkflowResult> StartProgressAsync(
        int requestId,
        CancellationToken cancellationToken = default);
    Task<RequestWorkflowResult> CompleteAsync(
        int requestId,
        CancellationToken cancellationToken = default);
    Task<StoredFile?> OpenEmployeeAttachmentAsync(
        int requestId,
        CancellationToken cancellationToken = default);
    Task<RequestWorkflowResult> StartSupplierWorkAsync(int id, Guid version, CancellationToken ct = default);
    Task<RequestWorkflowResult> RecordSupplierWorkAsync(int id, HossamFullAuth.ViewModels.SupplierPortal.SupplierJobUpdate model, CancellationToken ct = default);
    Task<RequestWorkflowResult> VerifySupplierWorkAsync(int id, Guid version, bool confirm, string? reason, CancellationToken ct = default);
    Task<StoredFile?> OpenEmployeeWorkAttachmentAsync(int requestId, int entryId, bool invoice, CancellationToken ct = default);
}
