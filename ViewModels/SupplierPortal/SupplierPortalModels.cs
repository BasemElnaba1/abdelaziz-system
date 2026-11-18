using HossamFullAuth.Services.Request;
using HossamFullAuth.Models.Entities;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.ViewModels.SupplierPortal;

public sealed record SupplierPortalModel(string Name, IReadOnlyList<SupplierPortalContract> Contracts, IReadOnlyList<SupplierPortalJob> Jobs)
{
    public string Filter { get; init; } = "all";
    public int TenantApprovalCount { get; init; }
    public int EmployeeApprovalCount { get; init; }
    public int VerificationCount { get; init; }
    public int NewCount { get; init; }
    public int UnderActionCount { get; init; }
    public int CompletedCount { get; init; }
    public int WaitingApprovalCount { get; init; }
}
public sealed record SupplierPortalContract(int Id, string Building, DateTime StartDate, DateTime EndDate, decimal Value, string Status);
public sealed record SupplierPortalJob(int Id, string Building, string Unit, DateTime SubmittedAt, string Description, string Status, bool HasPhoto, IReadOnlyList<SupplierPortalEntry> History)
{
    public IReadOnlyList<HossamFullAuth.ViewModels.Request.RequestTimelineStep> Timeline
    {
        get
        {
            var steps = HossamFullAuth.ViewModels.Request.RequestTimelinePresentation.Build(
                Lifecycle == RequestLifecycleStatus.AwaitingVerification ? RequestLifecycleStatus.InProgress : Lifecycle).ToList();
            // Reuse the shared lifecycle presentation, combining its two approval markers.
            var approval = steps[Lifecycle == RequestLifecycleStatus.AwaitingApproval ? 2 : 3] with { Label = "Approval" };
            steps.RemoveRange(2, 2);
            steps.Insert(2, approval);
            if (Lifecycle == RequestLifecycleStatus.AwaitingVerification || History.Any(e => e.IsVerificationSubmission))
            {
                if (Lifecycle == RequestLifecycleStatus.AwaitingVerification)
                    steps[3] = steps[3] with { State = HossamFullAuth.ViewModels.Request.RequestTimelineStepState.Completed };
                steps.Insert(4, new("Verification", Lifecycle == RequestLifecycleStatus.AwaitingVerification
                    ? HossamFullAuth.ViewModels.Request.RequestTimelineStepState.Current
                    : HossamFullAuth.ViewModels.Request.RequestTimelineStepState.Completed));
            }
            return steps;
        }
    }
    public int ServiceTypeId { get; init; }
    public IReadOnlyList<SupplierGood> AvailableGoods { get; init; } = [];
    public IReadOnlyList<RequestGood> RequiredGoods { get; init; } = [];
    public string Issue { get; init; } = "Maintenance request";
    public string DisplayStatus => Lifecycle == RequestLifecycleStatus.AwaitingVerification ? "Awaiting Verification" : Status;
    public string ActionLabel => Lifecycle switch
    {
        RequestLifecycleStatus.SupplierAssigned or RequestLifecycleStatus.Inspection when QuotationAmount == null => "Review Request",
        RequestLifecycleStatus.Approved when CostApproved => "Start Work",
        RequestLifecycleStatus.InProgress => "Complete Work",
        RequestLifecycleStatus.Completed => "View Completed Work",
        _ => "View Details"
    };
    public string TenantName { get; init; } = "";
    public RequestPriority Priority { get; init; }
    public int PhotoCount { get; init; }
    public CoverageType? Coverage { get; init; }
    public decimal? QuotationAmount { get; init; }
    public bool CostApproved { get; init; }
    public Guid Version { get; init; }
    public RequestLifecycleStatus Lifecycle { get; init; }
    public string BadgeClass { get; init; } = "";
    public IReadOnlyList<RequestVerificationDecision> Decisions { get; init; } = [];
}
public sealed record SupplierPortalEntry(int Id, DateTime RecordedAt, string ActionsTaken, string SpareParts, decimal Cost, bool HasInvoice, bool HasPhoto, bool Completed, bool IsVerificationSubmission = false);
public sealed class SupplierJobUpdate
{
    public Guid Version { get; set; }
    public bool SubmitForVerification { get; set; }
    [Required, StringLength(2000)] public string ActionsTaken { get; set; } = string.Empty;
    [StringLength(2000)] public string? SpareParts { get; set; }
    [Range(typeof(decimal), "0", "999999999.99")] public decimal Cost { get; set; }
    public IFormFile? Invoice { get; set; }
    public IFormFile? Photo { get; set; }
    public List<IFormFile> Photos { get; set; } = [];
    public IFormFile? BeforePhoto { get; set; }
    public bool Complete { get; set; }
}
public sealed record SupplierAccessAccount(string Id, string Name, string Email, DateTime RequestedAt, string Status, int? SupplierId);
public sealed record SupplierAccessOption(int Id, string Name, string Email);
public sealed record SupplierAccessModel(IReadOnlyList<SupplierAccessAccount> Accounts, IReadOnlyList<SupplierAccessOption> Suppliers);
