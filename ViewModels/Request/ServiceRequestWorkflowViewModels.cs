using HossamFullAuth.Services.Request;
using HossamFullAuth.Models.Entities;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HossamFullAuth.ViewModels.Request;

public static class RequestStatusPresentation
{
    public static string Label(StateOfRequest status) => RequestLifecycle.Present(status).Label;
}

public enum RequestTimelineStepState
{
    Completed,
    Current,
    Upcoming,
    Rejected
}

public sealed record RequestTimelineStep(string Label, RequestTimelineStepState State)
{
    public string BadgeClass => State switch
    {
        RequestTimelineStepState.Completed => "badge-green",
        RequestTimelineStepState.Current => "badge-blue ring-2",
        RequestTimelineStepState.Rejected => "badge-red",
        _ => "badge-slate opacity-60"
    };
}

public static class RequestTimelinePresentation
{
    public static IReadOnlyList<RequestTimelineStep> Build(StateOfRequest state, DateTime? pending = null, DateTime? verifiedAt = null, bool routed = false)
    {
        return Build(RequestLifecycle.Resolve(state, pending));
    }

    public static IReadOnlyList<RequestTimelineStep> Build(RequestLifecycleStatus lifecycle)
    {
        var index = lifecycle switch {
            RequestLifecycleStatus.Approved => 3,
            RequestLifecycleStatus.AwaitingApproval or RequestLifecycleStatus.AwaitingVerification => 2,
            RequestLifecycleStatus.SupplierAssigned or RequestLifecycleStatus.Inspection or RequestLifecycleStatus.UnderReview => 1,
            RequestLifecycleStatus.InProgress => 4,
            RequestLifecycleStatus.Completed => 5, _ => 0 };
        var labels = new[] { "Submitted", "Supplier Review", "Waiting Approval", "Approved", "In Progress", "Completed" };
        return labels.Select((label, i) => new RequestTimelineStep(label,
            i < index ? RequestTimelineStepState.Completed : i == index ? RequestTimelineStepState.Current : RequestTimelineStepState.Upcoming)).ToList();
    }
}

public sealed class TenantRequestCreateViewModel
{
    [Required(ErrorMessage = "Select the service you need.")]
    [Display(Name = "Service Type")]
    public int? ServiceTypeId { get; set; }

    [Required]
    [StringLength(2000, MinimumLength = 5)]
    public string Description { get; set; } = string.Empty;

    [Display(Name = "Photo or attachment")]
    public IFormFile? Attachment { get; set; }
    public List<IFormFile> Photos { get; set; } = [];

    public string UnitName { get; set; } = string.Empty;
    public IReadOnlyList<SelectListItem> ServiceTypes { get; set; } = [];
}

public sealed record TenantRequestListItem(
    int Id,
    string Reference,
    DateTime SubmittedDate,
    string ServiceType,
    string UnitName,
    string Description,
    StateOfRequest Status,
    string? SupplierName,
    bool HasAttachment,
    string? RejectionReason,
    DateTime? CompletedDate, DateTime? PendingVerificationAt = null, DateTime? VerifiedAt = null)
{
    public IReadOnlyList<RequestGood> RequiredGoods { get; init; } = [];
    public RequestPriority Priority { get; init; }
    public Guid Version { get; init; }
    public int PhotoCount { get; init; }
    public CoverageType? Coverage { get; init; }
    public decimal? QuotationAmount { get; init; }
    public string? QuotationDescription { get; init; }
    public RequestStatusView Presentation => RequestLifecycle.Present(Status, PendingVerificationAt, Coverage);
    public IReadOnlyList<RequestTimelineStep> Timeline => RequestTimelinePresentation.Build(Status, PendingVerificationAt, VerifiedAt, Coverage != null);
}

public sealed record TenantRequestSummary(int Active, int Waiting, int Completed);
public sealed record TenantRequestIndexViewModel(
    IReadOnlyList<TenantRequestListItem> Requests)
{
    public TenantRequestSummary Summary { get; init; } = new(0, 0, 0);
}

public static class TenantRequestListPresentation
{
    public static string Label(RequestStatusView status) => status.Lifecycle switch
    {
        RequestLifecycleStatus.SupplierAssigned or RequestLifecycleStatus.Inspection or RequestLifecycleStatus.UnderReview => "Under Review",
        RequestLifecycleStatus.AwaitingApproval or RequestLifecycleStatus.AwaitingVerification => "Waiting for Approval",
        RequestLifecycleStatus.InProgress => "Work in Progress",
        _ => status.Label
    };
}

public sealed record StaffRequestQueueItem(
    int Id,
    string Reference,
    string UserName,
    string TenantName,
    string PropertyName,
    string UnitName,
    string ServiceType,
    DateTime RequestDate,
    StateOfRequest Status, DateTime? PendingVerificationAt = null)
{
    public int? SupplierId { get; init; }
    public string SupplierName { get; init; } = "Unassigned";
    public IReadOnlyList<RequestGood> RequiredGoods { get; init; } = [];
    public CoverageType? Coverage { get; init; } public RequestPriority Priority { get; init; } public RequestStatusView Presentation => RequestLifecycle.Present(Status, PendingVerificationAt, Coverage); }

public sealed record GoodsUsageSummary(string Supplier, string Good, long CompletedQuantity, long OtherQuantity, int RequestCount);

public sealed record StaffRequestQueueViewModel(IReadOnlyList<StaffRequestQueueItem> Requests)
{
    public IReadOnlyList<GoodsUsageSummary> GoodsUsage { get; init; } = [];
    public string Tab { get; init; } = "all";
    public IReadOnlyDictionary<string, int> Counts { get; init; } = new Dictionary<string, int>();
    public IReadOnlyList<string> Properties { get; init; } = [];
    public IReadOnlyList<string> Services { get; init; } = [];
}

public sealed class StaffRequestReviewViewModel
{
    public DateTime? SupplierReviewedAt { get; init; }
    public DateTime? WorkStartedAt { get; init; }
    public DateTime? CompletedAt { get; init; }
    public DateTime? CostApprovedAt { get; init; }
    public string? CostApprovedBy { get; init; }

    public DateTime? SupplierAssignedAt { get; init; }
    public DateTime? SupplierViewedAt { get; init; }
    public HossamFullAuth.ViewModels.Expenses.RequestExpensePageViewModel? Financials { get; set; }
    public IReadOnlyList<RequestGood> RequiredGoods { get; init; } = [];
    public RequestPriority Priority { get; init; }
    public Guid Version { get; init; }
    public DateTime? VerifiedAt { get; init; }
    public DateTime? PendingVerificationAt { get; init; }
    public IReadOnlyList<SupplierJobEntry> WorkHistory { get; init; } = [];
    public IReadOnlyList<RequestVerificationDecision> VerificationDecisions { get; init; } = [];
    public int RequestId { get; init; }
    public int CategoryId { get; init; }
    public string? InternalNotes { get; init; }
    public IReadOnlyList<SelectListItem> Categories { get; init; } = [];
    public string Reference { get; init; } = string.Empty;
    public DateTime SubmittedDate { get; init; }
    public string ServiceType { get; init; } = string.Empty;
    public string UserName { get; init; } = string.Empty;
    public string TenantName { get; init; } = string.Empty;
    public string PropertyName { get; init; } = string.Empty;
    public string UnitName { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public StateOfRequest Status { get; init; }
    public string? SupplierName { get; init; }
    public string? RejectionReason { get; init; }
    public DateTime? CompletedDate { get; init; }
    public bool HasAttachment { get; init; }
    public int PhotoCount { get; init; }
    public CoverageType? Coverage { get; init; }
    public decimal? QuotationAmount { get; init; }
    public string? QuotationDescription { get; init; }
    public RequestStatusView Presentation => RequestLifecycle.Present(Status, PendingVerificationAt, Coverage);
    public IReadOnlyList<RequestTimelineStep> Timeline => RequestTimelinePresentation.Build(Status, PendingVerificationAt, VerifiedAt, Coverage != null);

    public IReadOnlyList<SelectListItem> Suppliers { get; init; } = [];
}

public sealed class RequestTransitionViewModel
{
    public Guid Version { get; set; }
    public int RequestId { get; set; }
}

public sealed class RequestRejectionViewModel
{
    public Guid Version { get; set; }
    public int RequestId { get; set; }

    [Required(ErrorMessage = "Enter a clear rejection reason.")]
    [StringLength(1000, MinimumLength = 5,
        ErrorMessage = "The rejection reason must be between 5 and 1000 characters.")]
    [Display(Name = "Rejection reason")]
    public string RejectionReason { get; set; } = string.Empty;
}

public sealed class RequestSupplierAssignmentViewModel
{
    public Guid Version { get; set; }
    public int RequestId { get; set; }

    [Required(ErrorMessage = "Select a supplier.")]
    [Display(Name = "Supplier")]
    public int? SupplierId { get; set; }
}

public sealed record TenantRequestCreateContext(
    string UnitName,
    IReadOnlyList<SelectListItem> ServiceTypes);

public sealed record ServiceRequestCreateResult(
    bool Succeeded,
    int? RequestId = null,
    bool TenantAccessDenied = false,
    string? Error = null)
{
    public static ServiceRequestCreateResult Success(int requestId) => new(true, requestId);
    public static ServiceRequestCreateResult Denied(string error) => new(false, TenantAccessDenied: true, Error: error);
    public static ServiceRequestCreateResult Failure(string error) => new(false, Error: error);
}

public sealed record RequestWorkflowResult(bool Succeeded, bool NotFound = false, string? Error = null)
{
    public static RequestWorkflowResult Success() => new(true);
    public static RequestWorkflowResult Missing() => new(false, NotFound: true);
    public static RequestWorkflowResult Failure(string error) => new(false, Error: error);
}

public sealed class RequestVerificationViewModel
{
    public int RequestId { get; set; }
    public Guid Version { get; set; }
    public string? ReturnReason { get; set; }
}
