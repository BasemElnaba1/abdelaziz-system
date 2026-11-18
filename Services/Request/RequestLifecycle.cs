using HossamFullAuth.Models.Enums;
using Entity = HossamFullAuth.Models.Entities.Request;

namespace HossamFullAuth.Services.Request;

// Work lifecycle is derived; StateOfRequest remains the financial-compatible persisted state.
public enum RequestLifecycleStatus { Unassigned, Inspection, AwaitingApproval, Submitted, UnderReview, Approved, SupplierAssigned, InProgress, AwaitingVerification, Completed, Rejected, Legacy }
public sealed record RequestStatusView(RequestLifecycleStatus Lifecycle, string Label, string BadgeClass);
public static class RequestLifecycle
{
    public static string PaymentLabel(CoverageType? coverage) => coverage switch {
        CoverageType.IncludedInContract => "Covered by Contract",
        CoverageType.TenantPaid => "Tenant Pays",
        CoverageType.OwnerExtraCharge => "Company Pays / Extra Expense", _ => "Awaiting supplier review"
    };
    public static RequestLifecycleStatus Resolve(StateOfRequest state, DateTime? pending) => pending != null
        ? RequestLifecycleStatus.AwaitingVerification : state switch
        {
            StateOfRequest.Unassigned => RequestLifecycleStatus.Unassigned,
            StateOfRequest.Inspection => RequestLifecycleStatus.Inspection,
            StateOfRequest.AwaitingApproval => RequestLifecycleStatus.AwaitingApproval,
            StateOfRequest.Submitted => RequestLifecycleStatus.Submitted,
            StateOfRequest.UnderReview => RequestLifecycleStatus.UnderReview,
            StateOfRequest.Approved => RequestLifecycleStatus.Approved,
            StateOfRequest.SupplierAssigned => RequestLifecycleStatus.SupplierAssigned,
            StateOfRequest.inprogress or StateOfRequest.PaidNotCompleted => RequestLifecycleStatus.InProgress,
            StateOfRequest.completed or StateOfRequest.CompletedNotPaid => RequestLifecycleStatus.Completed,
            StateOfRequest.Rejected => RequestLifecycleStatus.Rejected,
            _ => RequestLifecycleStatus.Legacy
        };
    public static RequestLifecycleStatus Resolve(Entity request) => Resolve(request.State, request.PendingVerificationAt);
    public static RequestStatusView Present(StateOfRequest state, DateTime? pending = null, CoverageType? coverage = null)
    {
        var lifecycle = Resolve(state, pending);
        var label = lifecycle switch {
            RequestLifecycleStatus.Unassigned or RequestLifecycleStatus.Submitted => "Submitted",
            RequestLifecycleStatus.Inspection or RequestLifecycleStatus.UnderReview or RequestLifecycleStatus.SupplierAssigned => "Supplier Review",
            RequestLifecycleStatus.AwaitingApproval => coverage switch {
                CoverageType.TenantPaid => "Waiting for Tenant Approval",
                CoverageType.OwnerExtraCharge => "Waiting for Employee Approval", _ => "Waiting Approval" },
            RequestLifecycleStatus.Approved => "Approved",
            RequestLifecycleStatus.InProgress => "In Progress",
            RequestLifecycleStatus.AwaitingVerification => "Waiting Approval",
            RequestLifecycleStatus.Completed => "Completed",
            RequestLifecycleStatus.Rejected => "Declined", _ => "Submitted"
        };
        var css = lifecycle switch {
            RequestLifecycleStatus.Rejected => "badge-red",
            RequestLifecycleStatus.Completed or RequestLifecycleStatus.Approved => "badge-green",
            RequestLifecycleStatus.UnderReview or RequestLifecycleStatus.AwaitingVerification or RequestLifecycleStatus.SupplierAssigned => "badge-amber",
            _ => "badge-blue"
        };
        return new(lifecycle, label, css);
    }
    public static IQueryable<Entity> Filter(IQueryable<Entity> query, RequestLifecycleStatus status) => status switch {
        RequestLifecycleStatus.AwaitingVerification => query.Where(r => r.PendingVerificationAt != null),
        RequestLifecycleStatus.InProgress => query.Where(r => r.PendingVerificationAt == null && (r.State == StateOfRequest.inprogress || r.State == StateOfRequest.PaidNotCompleted)),
        RequestLifecycleStatus.Completed => query.Where(r => r.PendingVerificationAt == null && (r.State == StateOfRequest.completed || r.State == StateOfRequest.CompletedNotPaid)),
        _ => query.Where(r => r.PendingVerificationAt == null && r.State == ToState(status))
    };
    private static StateOfRequest ToState(RequestLifecycleStatus status) => status switch {
        RequestLifecycleStatus.Unassigned => StateOfRequest.Unassigned, RequestLifecycleStatus.Inspection => StateOfRequest.Inspection, RequestLifecycleStatus.AwaitingApproval => StateOfRequest.AwaitingApproval,
        RequestLifecycleStatus.Submitted => StateOfRequest.Submitted, RequestLifecycleStatus.UnderReview => StateOfRequest.UnderReview,
        RequestLifecycleStatus.Approved => StateOfRequest.Approved, RequestLifecycleStatus.SupplierAssigned => StateOfRequest.SupplierAssigned,
        RequestLifecycleStatus.Rejected => StateOfRequest.Rejected, _ => StateOfRequest.EmailSent
    };
}
