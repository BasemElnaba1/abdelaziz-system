using HossamFullAuth.ViewModels.Dashboard;

namespace HossamFullAuth.Services.Dashboard;

public interface IDashboardManagerService
{
    DashboardPageViewModel GetDashboard(string displayName, DateTime asOfDate);
}
