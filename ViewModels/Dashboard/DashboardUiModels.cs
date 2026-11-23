using HossamFullAuth.ViewModels.UI;

namespace HossamFullAuth.ViewModels.Dashboard;

public sealed record DashboardPageViewModel(
    string UserName,
    IReadOnlyList<NavLinkItem> Navigation,
    IReadOnlyList<DashboardStatCardModel> Stats,
    DashboardOccupancyModel Occupancy,
    IReadOnlyList<DashboardRevenuePointModel> Revenue,
    IReadOnlyList<DashboardActivityModel> RecentActivity,
    DashboardExpenseSummaryModel ExpenseSummary,
    DashboardExpenseTrendModel ExpenseTrend,
    IReadOnlyList<DashboardRecentExpenseModel> RecentExpenses,
    string? UserSubtitle = null,
    string? WelcomeSubtitle = null)
{
    public DashboardUpcomingExpensesModel UpcomingExpenses { get; init; } = new(DateTime.Today, []);
    public IReadOnlyList<DashboardContractExpiryModel> ContractExpiry { get; init; } = [];
    public IReadOnlyList<DashboardChequeSummary> ChequeSummaries { get; init; } = [];
}

public sealed record DashboardUpcomingExpensesModel
{
    public DashboardUpcomingExpensesModel(DateTime fromDate, IReadOnlyList<DashboardUpcomingExpenseRow> expenses)
    {
        FromDate = fromDate.Date;
        ThroughDate = FromDate.AddDays(30);
        Expenses = expenses;
        TotalAmount = expenses.Sum(expense => expense.Amount);
    }

    public DateTime FromDate { get; }
    public DateTime ThroughDate { get; }
    public IReadOnlyList<DashboardUpcomingExpenseRow> Expenses { get; }
    public int Count => Expenses.Count;
    public decimal TotalAmount { get; }
}

public sealed record DashboardContractExpiryModel(int ContractId, string Property, string Tenant, DateTime EndDate, int Days)
{
    public string Status => Days < 0 ? "Expired" : "Expiring Soon";
    public string StatusVariant => Days < 0 ? "red" : "amber";
    public string DaysLabel => Days switch
    {
        -1 => "1 day expired",
        < -1 => $"{Math.Abs(Days)} days expired",
        1 => "1 day remaining",
        _ => $"{Days} days remaining"
    };
}

public sealed record DashboardChequeSummary(string Label, string Filter, int Count, decimal Amount);

public sealed record DashboardStatCardModel(
    string Title,
    string Value,
    string Icon,
    string AccentClass,
    string? SecondaryValue = null,
    string? Trend = null,
    bool IsPositiveTrend = true,
    string? Controller = null,
    string? Action = null,
    string? Fragment = null);

public sealed record DashboardOccupancyModel(
    int Total,
    int Occupied,
    int Vacant,
    int ReservedOrMaintenance,
    string Title = "Property Occupancy",
    string Subtitle = "Current unit distribution",
    string Controller = "Unit",
    string Action = "Index",
    decimal Expenses = 0m);

public sealed record DashboardRevenuePointModel(string Month, int Value, string Amount, decimal RawAmount);

public sealed record DashboardExpenseSummaryModel(
    decimal TotalExpenses,
    decimal ExpensesThisMonth,
    decimal PendingExpenses,
    int RecordCount);

public sealed record DashboardExpenseTrendPointModel(
    string Month,
    decimal Revenue,
    decimal Expenses,
    int RevenueValue,
    int ExpenseValue);

public enum DashboardTrendPeriod
{
    FiveYears,
    Year,
    Month,
    Week,
    Day
}

public sealed record DashboardExpenseTrendModel(
    DashboardTrendPeriod Period,
    IReadOnlyList<DashboardExpenseTrendPointModel> Points)
{
    public string PeriodLabel => Period switch
    {
        DashboardTrendPeriod.FiveYears => "Last 5 years",
        DashboardTrendPeriod.Year => "This year",
        DashboardTrendPeriod.Month => "This month",
        DashboardTrendPeriod.Week => "This week",
        DashboardTrendPeriod.Day => "Today",
        _ => "Custom"
    };
}

public sealed record DashboardRecentExpenseModel(
    int Id,
    string Description,
    string Supplier,
    string RelatedRecord,
    string RelatedRecordType,
    string Amount,
    string Date,
    string Status,
    string StatusVariant,
    string PaymentMethod);

public sealed record DashboardRevenueChartModel(
    IReadOnlyList<DashboardRevenuePointModel> Points,
    string Title = "Revenue Overview",
    string Subtitle = "Monthly collected revenue",
    string Controller = "Payment",
    string Action = "Index",
    string PeriodLabel = "Last 7 months")
{
    public IReadOnlyList<string> AxisLabels { get; } = BuildAxisLabels(Points);

    private static IReadOnlyList<string> BuildAxisLabels(
        IReadOnlyList<DashboardRevenuePointModel> points)
    {
        var maximum = points.Count == 0 ? 0 : points.Max(point => point.RawAmount);
        return
        [
            $"{maximum:N0}",
            $"{maximum * .75m:N0}",
            $"{maximum * .50m:N0}",
            $"{maximum * .25m:N0}",
            "0"
        ];
    }
}

public sealed record DashboardActivityModel(
    string Property,
    string Tenant,
    string Activity,
    string Date,
    string Amount,
    string Status,
    string StatusVariant,
    string Controller,
    string Action,
    int RouteId);

public sealed record DashboardActivityTableModel(
    IReadOnlyList<DashboardActivityModel> Items,
    string Title = "Recent Activity",
    string Subtitle = "Latest updates across your portfolio",
    string? LinkLabel = "View payments",
    string? LinkController = "Payment",
    string? LinkAction = "Index",
    string EmptyTitle = "No payment activity yet.",
    string EmptyMessage = "Payment activity will appear after contracts and payments are recorded.");

public static class DashboardNavigation
{
    public static IReadOnlyList<NavLinkItem> CreateTenantPortal(string activeController) =>
    [
        new NavLinkItem { Label = "Overview", Controller = "TenantPortal", Action = "Index", IsActive = activeController == "TenantPortal" },
        new NavLinkItem { Label = "Payments", Controller = "TenantPortal", Action = "Payments", IsActive = activeController == "TenantPortalPayments" },
        new NavLinkItem { Label = "Cheques", Controller = "TenantPortal", Action = "Cheques", IsActive = activeController == "TenantPortalCheques" },
        new NavLinkItem { Label = "Service Requests", Controller = "TenantRequest", Action = "Index", IsActive = activeController == "TenantRequest" }
    ];

    public static IReadOnlyList<NavLinkItem> CreateSupplierPortal(string activeSection) =>
    [
        new NavLinkItem { Label = "Overview", Controller = "SupplierPortal", Action = "Index", IsActive = activeSection == "Overview" },
        new NavLinkItem { Label = "My Contract", Controller = "SupplierPortal", Action = "Contract", IsActive = activeSection == "My Contract" },
        new NavLinkItem { Label = "Complaints / Jobs", Controller = "SupplierPortal", Action = "Jobs", IsActive = activeSection == "Complaints / Jobs" },
        new NavLinkItem { Label = "Completed Jobs", Controller = "SupplierPortal", Action = "Completed", IsActive = activeSection == "Completed Jobs" }
    ];

    public static IReadOnlyList<NavLinkItem> Create(string activeController) =>
    [
        new NavLinkItem { Label = "Dashboard", Controller = "Dashboard", Action = "Index", IsActive = activeController == "Dashboard" },
        new NavLinkItem { Label = "Properties", Controller = "Project", Action = "Index", IsActive = activeController == "Project" },
        new NavLinkItem { Label = "Units", Controller = "Unit", Action = "Index", IsActive = activeController == "Unit" },
        new NavLinkItem { Label = "Owners", Controller = "Owner", Action = "Index", IsActive = activeController == "Owner" },
        new NavLinkItem { Label = "Tenants", Controller = "Tenant", Action = "Index", IsActive = activeController == "Tenant" },
        new NavLinkItem { Label = "Suppliers", Controller = "Supplier", Action = "Index", IsActive = activeController == "Supplier" },
        new NavLinkItem { Label = "Supplier Contracts", Controller = "SupplierContract", Action = "Index", IsActive = activeController == "SupplierContract" },
        new NavLinkItem { Label = "Expenses", Controller = "Expenses", Action = "Index", IsActive = activeController == "Expenses" },
        new NavLinkItem { Label = "Contracts", Controller = "Contract", Action = "Index", IsActive = activeController == "Contract" },
        new NavLinkItem { Label = "Payments", Controller = "Payment", Action = "Index", IsActive = activeController == "Payment" },
        new NavLinkItem { Label = "Cheques", Controller = "Cheque", Action = "Index", IsActive = activeController == "Cheque" },
        new NavLinkItem { Label = "Reports", Controller = "Report", Action = "Index", IsActive = activeController == "Report" }
    ];

    public static DashboardPageViewModel CreateShell(string? userName, string activeController) => new(
        string.IsNullOrWhiteSpace(userName) ? "User" : userName,
        Create(activeController),
        [],
        new DashboardOccupancyModel(0, 0, 0, 0),
        [],
        [],
        new DashboardExpenseSummaryModel(0, 0, 0, 0),
        new DashboardExpenseTrendModel(DashboardTrendPeriod.Year, []),
        []);

    public static DashboardPageViewModel CreateOwnerShell(
        string? userName,
        bool projectsActive = false) => new(
        string.IsNullOrWhiteSpace(userName) ? "Owner" : userName,
        [
            new NavLinkItem
            {
                Label = "Dashboard",
                Controller = "OwnerDashboard",
                Action = "Index",
                IsActive = !projectsActive
            }
        ],
        [],
        new DashboardOccupancyModel(0, 0, 0, 0),
        [],
        [],
        new DashboardExpenseSummaryModel(0, 0, 0, 0),
        new DashboardExpenseTrendModel(DashboardTrendPeriod.Year, []),
        [],
        "Owner",
        "Here’s an overview of your real estate portfolio.");
}
