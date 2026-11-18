using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Request;
using HossamFullAuth.Services.Pagination;

namespace HossamFullAuth.ViewModels.Request;

// Queue display only: never changes a request or grants an operation.
public static class RequestQueuePresentation
{
    public static bool NeedsAction(StaffRequestQueueItem row) =>
        row.Presentation.Lifecycle == RequestLifecycleStatus.AwaitingApproval && row.Coverage == CoverageType.OwnerExtraCharge;

    public static string ActionLabel(StaffRequestQueueItem row) => NeedsAction(row) ? "Approve Cost" : "View";

    public static RequestStatusView Badge(StaffRequestQueueItem row) => row.Presentation with
    {
        BadgeClass = row.Presentation.Lifecycle switch
        {
            RequestLifecycleStatus.Completed or RequestLifecycleStatus.Approved => "badge-green",
            RequestLifecycleStatus.SupplierAssigned or RequestLifecycleStatus.Inspection or RequestLifecycleStatus.UnderReview or RequestLifecycleStatus.AwaitingApproval or RequestLifecycleStatus.AwaitingVerification => "badge-amber",
            RequestLifecycleStatus.Rejected or RequestLifecycleStatus.Unassigned => "badge-red",
            _ => "badge-blue"
        }
    };

    public static StaffRequestQueueViewModel Build(IReadOnlyList<StaffRequestQueueItem> source, ListPagination filters)
    {
        IEnumerable<StaffRequestQueueItem> rows = source;
        if (filters.Value("property") is { Length: > 0 } property) rows = rows.Where(r => r.PropertyName == property);
        if (filters.Value("service") is { Length: > 0 } service) rows = rows.Where(r => r.ServiceType == service);
        if (Enum.TryParse<RequestPriority>(filters.Value("priority"), out var priority) && Enum.IsDefined(priority)) rows = rows.Where(r => r.Priority == priority);
        if (filters.Date("date") is { } date) rows = rows.Where(r => r.RequestDate.Date == date.Date);
        var matching = rows.ToList();
        var tab = filters.Value("tab");
        var counts = new Dictionary<string, int>
        {
            ["action"] = matching.Count(NeedsAction),
            ["review"] = matching.Count(IsReview),
            ["progress"] = matching.Count(r => r.Presentation.Lifecycle == RequestLifecycleStatus.InProgress),
            ["completed"] = matching.Count(r => r.Presentation.Lifecycle == RequestLifecycleStatus.Completed),
            ["all"] = matching.Count
        };
        if (!counts.ContainsKey(tab)) tab = "all";
        rows = tab switch
        {
            "action" => matching.Where(NeedsAction),
            "review" => matching.Where(IsReview),
            "progress" => matching.Where(r => r.Presentation.Lifecycle == RequestLifecycleStatus.InProgress),
            "completed" => matching.Where(r => r.Presentation.Lifecycle == RequestLifecycleStatus.Completed),
            _ => matching
        };
        var selectedRows = rows.ToList();
        var goodsSearch = filters.Value("goods");
        var usage = selectedRows.SelectMany(r => r.RequiredGoods
            .Where(g => goodsSearch == "" || g.Name.Contains(goodsSearch, StringComparison.OrdinalIgnoreCase))
            .Select(g => new { Request = r, Good = g }))
            .GroupBy(x => new { x.Request.SupplierId, x.Request.SupplierName, x.Good.SupplierGoodId, x.Good.Name })
            .Select(g => new GoodsUsageSummary(g.Key.SupplierName, g.Key.Name,
                g.Where(x => x.Request.Presentation.Lifecycle == RequestLifecycleStatus.Completed).Sum(x => (long)x.Good.Quantity),
                g.Where(x => x.Request.Presentation.Lifecycle != RequestLifecycleStatus.Completed).Sum(x => (long)x.Good.Quantity),
                g.Select(x => x.Request.Id).Distinct().Count()))
            .OrderBy(x => x.Supplier).ThenBy(x => x.Good).ToList();
        return new(selectedRows.OrderByDescending(NeedsAction).ThenByDescending(r => r.Priority).ThenByDescending(r => r.RequestDate).ThenByDescending(r => r.Id).ToList())
        {
            GoodsUsage = usage, Tab = tab, Counts = counts,
            Properties = source.Select(r => r.PropertyName).Distinct().OrderBy(x => x).ToList(),
            Services = source.Select(r => r.ServiceType).Distinct().OrderBy(x => x).ToList()
        };
    }

    private static bool IsReview(StaffRequestQueueItem row) => row.Presentation.Lifecycle is
        RequestLifecycleStatus.SupplierAssigned or RequestLifecycleStatus.Inspection or RequestLifecycleStatus.UnderReview;
}
