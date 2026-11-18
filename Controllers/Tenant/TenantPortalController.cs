using HossamFullAuth.Security;
using HossamFullAuth.Services.Tenant;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.UI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Tenant;

[Authorize(Policy = AuthorizationPolicies.TenantPortalUsersOnly)]
public sealed class TenantPortalController(
    ICurrentTenantService currentTenantService,
    ITenantPortalDashboardService dashboardService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? contractId = null)
    {
        var dashboard = await dashboardService.GetDashboardAsync(
            contractId,
            HttpContext.RequestAborted, "payments");
        if (dashboard == null)
        {
            if (await currentTenantService.GetCurrentTenantAsync(HttpContext.RequestAborted) != null)
                return NotFound();

            SetNavigation();
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return View("~/Views/Shared/TenantPortalUnlinked.cshtml");
        }

        SetNavigation();
        return View(dashboard);
    }

    [HttpGet]
    public async Task<IActionResult> ContractDetails(int id)
    {
        var dashboard = await dashboardService.GetDashboardAsync(id, HttpContext.RequestAborted);
        if (dashboard?.Contract == null)
            return NotFound();

        SetNavigation();
        return View(dashboard);
    }

    [HttpGet]
    public async Task<IActionResult> Payments(int? contractId = null)
    {
        var dashboard = await dashboardService.GetDashboardAsync(contractId, HttpContext.RequestAborted, "payments");
        if (dashboard == null)
            return NotFound();

        SetNavigation("TenantPortalPayments");
        return View(dashboard);
    }

    [HttpGet]
    public async Task<IActionResult> Cheques(int? contractId = null)
    {
        var dashboard = await dashboardService.GetDashboardAsync(contractId, HttpContext.RequestAborted, "cheques");
        if (dashboard == null)
            return NotFound();

        SetNavigation("TenantPortalCheques");
        return View(dashboard);
    }

    private void SetNavigation(string activeController = "TenantPortal") =>
        ViewData["TopNavbarModel"] = new TopNavbarModel
    {
        BrandTitle = "Tenant Portal",
        BrandSubtitle = "My account",
        BrandController = "TenantPortal",
        BrandAction = "Index",
        NavItems = DashboardNavigation.CreateTenantPortal(activeController)
    };
}
