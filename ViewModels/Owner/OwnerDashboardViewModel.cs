using HossamFullAuth.ViewModels.Dashboard;

namespace HossamFullAuth.ViewModels.Owner;

public sealed class OwnerDashboardViewModel
{
    public string OwnerName { get; init; } = string.Empty;
    public string PortalEmail { get; init; } = string.Empty;
    public IReadOnlyList<OwnerDashboardProjectViewModel> Projects { get; init; } = [];
    public decimal TotalIncome { get; set; }
    public decimal MonthlyIncome { get; set; }
    public int CollectedDateUnknownCount { get; set; }
    public decimal CollectedDateUnknownIncome { get; set; }
    public IReadOnlyList<DashboardRevenuePointModel> IncomeOverview { get; set; } = [];
    public IReadOnlyList<DashboardActivityModel> RecentPayments { get; set; } = [];
    public int TotalUnits { get; init; }
    public int OccupiedUnits { get; init; }
    public int VacantUnits { get; init; }
    public int ReturnedCheques { get; init; }
    public int ExpiredContracts { get; init; }
    public int OtherUnits { get; init; }
    public decimal OccupancyRate { get; init; }
}

public sealed class OwnerDashboardProjectViewModel
{
    public int ProjectId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public string Location { get; init; } = string.Empty;
    public decimal OwnershipPercentage { get; init; }
    public int TotalUnits { get; init; }
    public int OccupiedUnits { get; init; }
    public int VacantUnits { get; init; }
    public decimal OccupancyRate { get; init; }
    public decimal TotalPropertyIncome { get; set; }
    public decimal MonthlyPropertyIncome { get; set; }
    public decimal OwnerIncomeShare { get; set; }
    public decimal MonthlyOwnerIncomeShare { get; set; }
}
