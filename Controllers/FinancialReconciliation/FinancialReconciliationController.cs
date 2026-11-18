using HossamFullAuth.Security;
using HossamFullAuth.Services.FinancialReconciliation;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.FinancialReconciliation;

[Authorize(Policy = AuthorizationPolicies.AdministratorsOnly)]
public sealed class FinancialReconciliationController : Controller
{
    private readonly IFinancialReconciliationService _service;

    public FinancialReconciliationController(IFinancialReconciliationService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        [FromQuery] FinancialReconciliationQuery query,
        CancellationToken cancellationToken)
    {
        var model = await _service.GetIndexAsync(
            query,
            User.Identity?.Name,
            cancellationToken);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var model = await _service.GetDetailsAsync(
            id,
            User.Identity?.Name,
            cancellationToken);
        return model == null ? NotFound() : View(model);
    }
}
