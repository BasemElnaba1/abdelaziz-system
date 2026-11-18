using HossamFullAuth.Security;
using HossamFullAuth.Services.Supplier;
using HossamFullAuth.ViewModels.Supplier;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Supplier;

[Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
public sealed class SupplierController(ISupplierManagerServices suppliers) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, int? serviceTypeId, CancellationToken cancellationToken) =>
        View(await suppliers.GetIndexAsync(search, serviceTypeId, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new CreateSupplierViewModel { ServiceOptions = await suppliers.GetServiceOptionsAsync(cancellationToken) };
        return IsModalRequest() ? PartialView("Components/_SupplierCreateModalForm", model) : View(model);
    }

    private bool IsModalRequest() =>
        string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

    private IActionResult CreateForm(CreateSupplierViewModel model)
    {
        if (!IsModalRequest()) return View("Create", model);
        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        return PartialView("Components/_SupplierCreateModalForm", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateSupplierViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            model.ServiceOptions = await suppliers.GetServiceOptionsAsync(cancellationToken);
            return CreateForm(model);
        }

        var result = await suppliers.CreateAsync(model, cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            model.ServiceOptions = await suppliers.GetServiceOptionsAsync(cancellationToken);
            return CreateForm(model);
        }

        if (IsModalRequest()) return Json(new { supplierId = result.SupplierId, supplierName = model.Name.Trim() });
        TempData["SuccessMessage"] = "Supplier created successfully.";
        return RedirectToAction(nameof(Details), new { id = result.SupplierId });
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        int id,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken cancellationToken)
    {
        if (fromDate.HasValue != toDate.HasValue)
            ModelState.AddModelError(string.Empty, "Enter both From Date and To Date, or leave both empty.");
        else if (fromDate.HasValue && fromDate.Value.Date > toDate!.Value.Date)
            ModelState.AddModelError(string.Empty, "From Date must be on or before To Date.");

        var model = await suppliers.GetDetailsAsync(id, fromDate, toDate, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await suppliers.GetEditAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EditSupplierViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id) return BadRequest();
        if (!ModelState.IsValid)
        {
            model.ServiceOptions = await suppliers.GetServiceOptionsAsync(cancellationToken);
            return View(model);
        }

        var result = await suppliers.EditAsync(model, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.Error == "Supplier was not found.") return NotFound();
            ModelState.AddModelError(string.Empty, result.Error!);
            model.ServiceOptions = await suppliers.GetServiceOptionsAsync(cancellationToken);
            return View(model);
        }

        TempData["SuccessMessage"] = "Supplier updated successfully.";
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var model = await suppliers.GetDetailsAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost, ActionName(nameof(Delete))]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteConfirmed(int id)
    {
        var result = suppliers.Delete(id);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.Error;
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["SuccessMessage"] = "Supplier deleted successfully.";
        return RedirectToAction(nameof(Index));
    }
}
