using HossamFullAuth.Models;
using HossamFullAuth.Services.Dashboard;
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

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        var displayName = !string.IsNullOrWhiteSpace(user?.FullName)
            ? user.FullName
            : User.Identity?.Name ?? "User";

        return View(_dashboardManagerService.GetDashboard(displayName, DateTime.Today));
    }
}
