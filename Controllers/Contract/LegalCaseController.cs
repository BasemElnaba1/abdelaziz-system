using HossamFullAuth.Security;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.ViewModels.Contract;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Contract;

[Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
public sealed class LegalCaseController(IContractLifecycleService lifecycleService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? status = "all",
        string? search = null,
        int? openCaseId = null,
        CancellationToken cancellationToken = default)
    {
        var model = await lifecycleService.GetLegalCasesReportAsync(
            status,
            search,
            openCaseId,
            cancellationToken);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken = default)
    {
        var drawer = await lifecycleService.GetLegalCaseDetailsAsync(id, cancellationToken);
        return drawer == null ? NotFound() : Json(drawer);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Settle(
        SettleLegalCaseInput input,
        CancellationToken cancellationToken = default)
    {
        var result = await lifecycleService.SettleLegalCaseAsync(input, cancellationToken);
        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Message;
        }

        return RedirectToAction(nameof(Index), new { openCaseId = input.LegalCaseId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkBadDebt(
        MarkLegalCaseBadDebtInput input,
        CancellationToken cancellationToken = default)
    {
        var result = await lifecycleService.MarkLegalCaseBadDebtAsync(input, cancellationToken);
        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Message;
        }

        return RedirectToAction(nameof(Index), new { openCaseId = input.LegalCaseId });
    }
}
