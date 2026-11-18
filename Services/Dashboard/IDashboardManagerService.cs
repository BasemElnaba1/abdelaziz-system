using HossamFullAuth.ViewModels.Dashboard;

namespace HossamFullAuth.Services.Dashboard;

public interface IDashboardManagerService
{
    Task<DashboardPageViewModel> GetDashboardAsync(
        string displayName,
        DateTime asOfDate,
        DashboardTrendPeriod trendPeriod = DashboardTrendPeriod.Year,
        CancellationToken cancellationToken = default);

    Task<DashboardExpenseTrendModel> GetExpenseTrendAsync(
        DateTime asOfDate,
        DashboardTrendPeriod trendPeriod = DashboardTrendPeriod.Year,
        CancellationToken cancellationToken = default);
}
