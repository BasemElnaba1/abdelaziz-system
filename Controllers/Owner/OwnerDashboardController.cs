using System.Security.Claims;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Owner;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Owner;

[Authorize(Policy = AuthorizationPolicies.OwnersOnly)]
public sealed class OwnerDashboardController : Controller
{
    private readonly IOwnerManagerService _ownerManagerService;

    public OwnerDashboardController(IOwnerManagerService ownerManagerService)
    {
        _ownerManagerService = ownerManagerService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Forbid();
        }

        var model = await _ownerManagerService.GetPortalDashboard(userId, HttpContext.RequestAborted);
        return model == null ? Forbid() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Project(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Forbid();
        }

        var model = await _ownerManagerService.GetPortalProject(userId, id, HttpContext.RequestAborted);
        return model == null ? NotFound() : View(model);
    }
}
