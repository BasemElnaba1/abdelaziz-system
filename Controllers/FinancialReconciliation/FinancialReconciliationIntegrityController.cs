using HossamFullAuth.Security;
using HossamFullAuth.Services.FinancialReconciliation;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.FinancialReconciliation;

[Authorize(Policy = AuthorizationPolicies.AdministratorsOnly)]
[Route("FinancialReconciliation/Integrity")]
public sealed class FinancialReconciliationIntegrityController : Controller
{
    private readonly IFinancialReconciliationIntegrityService _service;

    public FinancialReconciliationIntegrityController(IFinancialReconciliationIntegrityService service)
    {
        _service = service;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] FinancialReconciliationIntegrityFilter filter,
        CancellationToken cancellationToken)
    {
        var model = await _service.GetIndexAsync(filter, User.Identity?.Name, cancellationToken);
        return model == null ? Forbid() : View(model);
    }

    [HttpGet("{executionId:int}")]
    public async Task<IActionResult> Details(int executionId, CancellationToken cancellationToken)
    {
        var model = await _service.GetDetailsAsync(executionId, User.Identity?.Name, cancellationToken);
        return model == null ? NotFound() : View(model);
    }
}
