using HossamFullAuth.Security;
using HossamFullAuth.Services.Supplier;
using HossamFullAuth.ViewModels.SupplierPortal;
using HossamFullAuth.ViewModels.UI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Supplier;

[Authorize(Policy = AuthorizationPolicies.SupplierPortalUsersOnly)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SupplierPortalController(SupplierPortalService portal, HossamFullAuth.Services.Request.IServiceRequestWorkflowService workflow) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Goods(int? id)
    {
        var model = await portal.GoodsAsync(id);
        if (model == null) return NotFound();
        Navigation("Goods");
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveGood(SupplierGoodInput input, int? requestId)
    {
        var json = Request.Headers.Accept.ToString().Contains("application/json");
        if (ModelState.IsValid)
        {
            var result = await portal.SaveGoodAsync(input, requestId);
            if (result.Error == null)
            {
                if (json) return Json(new { id = result.Id, name = input.Name.Trim() });
                return requestId.HasValue ? RedirectToAction(nameof(Details), new { id = requestId }) : RedirectToAction(nameof(Goods));
            }
            ModelState.AddModelError(string.Empty, result.Error);
        }
        if (json) return UnprocessableEntity(new { error = "The good could not be saved. Check the name and service." });
        if (requestId.HasValue)
        {
            var job = await portal.JobAsync(requestId.Value);
            if (job == null) return NotFound();
            Navigation("Complaints / Jobs");
            Response.StatusCode = 422;
            return View("Details", job);
        }
        var model = await portal.GoodsAsync(input.Id == 0 ? null : input.Id);
        if (model == null) return NotFound();
        Navigation("Goods");
        Response.StatusCode = 422;
        return View("Goods", model with { Input = input });
    }

    [HttpGet]
    public async Task<IActionResult> Photo(int id, int index)
    {
        var file = await workflow.OpenPhotoAsync(id, index, HttpContext.RequestAborted);
        return file == null ? NotFound() : File(file.Stream, file.ContentType);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Quote(int id, Guid version, decimal? amount, string description, HossamFullAuth.Models.Enums.CoverageType? coverage, IFormFile? quotation, List<RequiredGoodInput>? goods)
    {
        if (!ModelState.IsValid || !amount.HasValue) return UnprocessableEntity("Enter an estimated repair cost and select one payment responsibility.");
        var result = await workflow.QuoteAsync(id, version, amount.Value, description, HttpContext.RequestAborted, coverage, quotation, goods);
        if (result.NotFound) return NotFound();
        if (!result.Succeeded) return UnprocessableEntity(result.Error);
        return RedirectToAction(nameof(Details), new { id });
    }
    [HttpGet] public Task<IActionResult> Index() => Dashboard("Overview");
    [HttpGet] public Task<IActionResult> Contract() => Dashboard("My Contract");
    [HttpGet] public Task<IActionResult> Jobs() => Dashboard("Complaints / Jobs");
    [HttpGet] public Task<IActionResult> Completed() => Dashboard("Completed Jobs");

    private async Task<IActionResult> Dashboard(string section)
    {
        var model = await portal.DashboardAsync(section);
        if (model == null) return Forbid();
        Navigation(section);
        ViewData["Section"] = section;
        return View("Index", model);
    }

    [HttpGet] public async Task<IActionResult> Details(int id)
    {
        var model = await portal.JobAsync(id);
        if (model == null) return NotFound();
        Navigation("Complaints / Jobs");
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(int id, Guid version)
    {
        var job = await portal.JobAsync(id);
        if (job == null) return NotFound();
        var error = await portal.StartAsync(id, version);
        if (error == null) return RedirectToAction(nameof(Details), new { id });
        ModelState.AddModelError(string.Empty, error);
        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        Navigation("Complaints / Jobs");
        return View("Details", job);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(int id, SupplierJobUpdate model)
    {
        var job = await portal.JobAsync(id);
        if (job == null) return NotFound();
        if (ModelState.IsValid)
        {
            var error = await portal.UpdateAsync(id, model);
            if (error == null)
            {
                TempData["SuccessMessage"] = "Request completed.";
                return RedirectToAction(nameof(Details), new { id });
            }
            ModelState.AddModelError(string.Empty, error);
        }
        Navigation("Complaints / Jobs");
        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        return View("Details", job);
    }

    [HttpGet] public async Task<IActionResult> Attachment(int id, int? entryId, bool invoice = false)
    {
        var file = await portal.AttachmentAsync(id, entryId, invoice);
        if (file == null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Stream, file.ContentType);
    }

    private void Navigation(string section) => ViewData["TopNavbarModel"] =
        HossamFullAuth.ViewModels.Dashboard.DashboardNavigation.CreateSupplierPortal(section);
}
