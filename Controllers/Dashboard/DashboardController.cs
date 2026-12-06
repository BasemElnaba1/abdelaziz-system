using HossamFullAuth.Models;
using HossamFullAuth.Services.Dashboard;
using HossamFullAuth.ViewModels.Dashboard;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Dashboard;

[Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
public class DashboardController : Controller
{
    private readonly IDashboardManagerService _dashboardManagerService;
    private readonly UserManager<Users> _userManager;

    public DashboardController(
        IDashboardManagerService dashboardManagerService,
        UserManager<Users> userManager)
    {
        _dashboardManagerService = dashboardManagerService;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        DashboardTrendPeriod? period,
        [FromServices] HossamFullAuth.Services.Unit.IUnitOccupancySyncService occupancySync)
    {
        await occupancySync.ReleaseExpiredUnitsAsync(HttpContext.RequestAborted);
        var user = await _userManager.GetUserAsync(User);
        var displayName = !string.IsNullOrWhiteSpace(user?.FullName)
            ? user.FullName
            : User.Identity?.Name ?? "User";

        return View(await _dashboardManagerService.GetDashboardAsync(
            displayName,
            DateTime.Today,
            period ?? DashboardTrendPeriod.Year,
            HttpContext.RequestAborted));
    }

    [HttpGet]
    public async Task<IActionResult> FinancialTrendChart(DashboardTrendPeriod? period)
    {
        var trend = await _dashboardManagerService.GetExpenseTrendAsync(
            DateTime.Today,
            period ?? DashboardTrendPeriod.Year,
            HttpContext.RequestAborted);

        return PartialView("~/Views/Dashboard/Components/_FinancialTrendChart.cshtml", trend);
    }
}
