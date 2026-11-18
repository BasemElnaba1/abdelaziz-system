using HossamFullAuth.Security;
using HossamFullAuth.Services.Supplier;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Supplier;

[Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
public sealed class SupplierAccessController(SupplierPortalService portal) : Controller
{
    [HttpGet] public async Task<IActionResult> Index() => View(await portal.AccountsAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(string applicationUserId, int supplierId)
        => await Decision(applicationUserId, supplierId, true);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(string applicationUserId)
        => await Decision(applicationUserId, null, false);

    private async Task<IActionResult> Decision(string id, int? supplierId, bool approve)
    {
        var error = await portal.DecideAsync(id, supplierId, approve);
        TempData[error == null ? "SuccessMessage" : "ErrorMessage"] = error ?? (approve ? "Supplier account approved and linked." : "Supplier portal access rejected.");
        return RedirectToAction(nameof(Index));
    }
}
