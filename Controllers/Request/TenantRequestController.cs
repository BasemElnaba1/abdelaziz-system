using HossamFullAuth.Security;
using HossamFullAuth.Services.Request;
using HossamFullAuth.Services.Tenant;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.UI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Request;

[Authorize(Policy = AuthorizationPolicies.TenantPortalUsersOnly)]
[Route("MyRequests")]
public sealed class TenantRequestController(
    IServiceRequestWorkflowService workflow,
    ICurrentTenantService currentTenantService) : Controller
{
    [HttpGet("{id:int}/Photo/{index:int}")]
    public async Task<IActionResult> Photo(int id, int index)
    {
        var file = await workflow.OpenPhotoAsync(id, index, HttpContext.RequestAborted);
        return file == null ? NotFound() : File(file.Stream, file.ContentType);
    }
    [HttpPost("{id:int}/ApproveCost"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveCost(int id, Guid version)
    {
        var result = await workflow.ApproveCostAsync(id, version, HttpContext.RequestAborted);
        if (result.NotFound) return NotFound();
        if (!result.Succeeded) return UnprocessableEntity(result.Error);
        return RedirectToAction(nameof(Details), new { id });
    }
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var requests = await workflow.GetForCurrentTenantAsync(HttpContext.RequestAborted);
        if (requests == null)
            return UnlinkedTenant();

        SetNavigation();
        return View(new TenantRequestIndexViewModel(requests)
        { Summary = await workflow.GetCurrentTenantRequestSummaryAsync(HttpContext.RequestAborted) ?? new(0, 0, 0) });
    }

    [HttpGet("Create")]
    public async Task<IActionResult> Create()
    {
        var context = await workflow.GetCreateContextAsync(HttpContext.RequestAborted);
        if (context == null)
            return UnlinkedTenant();

        SetNavigation();
        var model = new TenantRequestCreateViewModel();
        ApplyContext(model, context);
        if (string.IsNullOrWhiteSpace(context.UnitName))
        {
            ModelState.AddModelError(string.Empty,
                "A single active unit could not be resolved from your current contract. Please contact management.");
        }
        return View(model);
    }

    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TenantRequestCreateViewModel model)
    {
        var context = await workflow.GetCreateContextAsync(HttpContext.RequestAborted);
        if (context == null)
            return UnlinkedTenant();

        ApplyContext(model, context);
        if (string.IsNullOrWhiteSpace(context.UnitName))
            ModelState.AddModelError(string.Empty,
                "A single active unit could not be resolved from your current contract. Please contact management.");

        if (!ModelState.IsValid)
        {
            SetNavigation();
            return View(model);
        }

        var result = await workflow.CreateForCurrentTenantAsync(
            model.ServiceTypeId!.Value,
            model.Description,
            model.Attachment,
            HttpContext.RequestAborted, model.Photos);
        if (result.TenantAccessDenied)
            return UnlinkedTenant();
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error ?? "The request could not be submitted.");
            SetNavigation();
            return View(model);
        }

        TempData["SuccessMessage"] = "Your service request was submitted.";
        return RedirectToAction(nameof(Details), new { id = result.RequestId });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        if (await currentTenantService.GetCurrentTenantAsync(HttpContext.RequestAborted) == null)
            return UnlinkedTenant();

        var request = await workflow.GetForCurrentTenantAsync(id, HttpContext.RequestAborted);
        if (request == null)
            return NotFound();

        SetNavigation();
        return View(request);
    }

    [HttpGet("{id:int}/Attachment")]
    public async Task<IActionResult> Attachment(int id)
    {
        if (await currentTenantService.GetCurrentTenantAsync(HttpContext.RequestAborted) == null)
            return UnlinkedTenant();

        var file = await workflow.OpenCurrentTenantAttachmentAsync(id, HttpContext.RequestAborted);
        return file == null
            ? NotFound()
            : File(file.Stream, file.ContentType, file.FileName);
    }

    private IActionResult UnlinkedTenant()
    {
        SetNavigation();
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View("~/Views/Shared/TenantPortalUnlinked.cshtml");
    }

    private void SetNavigation() => ViewData["TopNavbarModel"] = new TopNavbarModel
    {
        BrandTitle = "Tenant Portal",
        BrandSubtitle = "Service requests",
        BrandController = "TenantPortal",
        BrandAction = "Index",
        NavItems = DashboardNavigation.CreateTenantPortal("TenantRequest")
    };

    private static void ApplyContext(
        TenantRequestCreateViewModel model,
        TenantRequestCreateContext context)
    {
        model.UnitName = context.UnitName;
        model.ServiceTypes = context.ServiceTypes;
    }
}
