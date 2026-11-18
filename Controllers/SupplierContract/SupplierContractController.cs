using HossamFullAuth.Security;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.SupplierContract;
using HossamFullAuth.ViewModels.SupplierContractViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.SupplierContract;

[Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
public sealed class SupplierContractController(
    ISupplierContractManagerService contracts,
    IFileStorageService fileStorage) : Controller
{
    [HttpGet]
    public async Task<IActionResult> ExportExcel(int? supplierId,
        [FromServices] ISupplierContractQueryService query, CancellationToken cancellationToken)
    {
        var page = await query.GetIndexAsync(supplierId, cancellationToken, paginate: false);
        return File(HossamFullAuth.Services.Export.ListExcelExport.SupplierContracts(page.Contracts),
            HossamFullAuth.Services.Export.ListExcelExport.ContentType, "Supplier-Contracts.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? supplierId, CancellationToken cancellationToken) =>
        View(await contracts.GetIndexAsync(supplierId, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Create(int? supplierId, CancellationToken cancellationToken) =>
        View(await contracts.GetCreateAsync(supplierId, cancellationToken));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateSupplierContractPageViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await contracts.PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        var result = await contracts.CreateAsync(model, cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await contracts.PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        TempData["SuccessMessage"] = "Supplier contract created successfully.";
        return RedirectToAction(nameof(Details), new { id = result.ContractId });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var model = await contracts.GetDetailsAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await contracts.GetEditAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EditSupplierContractPageViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id) return BadRequest();
        if (!ModelState.IsValid)
        {
            await contracts.PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        var result = await contracts.EditAsync(model, cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await contracts.PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        TempData["SuccessMessage"] = "Supplier contract updated successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Close(int id, CancellationToken cancellationToken)
    {
        var model = await contracts.GetDetailsAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost, ActionName(nameof(Close))]
    [ValidateAntiForgeryToken]
    public IActionResult CloseConfirmed(int id)
    {
        var result = contracts.Close(id);
        if (!result.Succeeded) return NotFound();
        TempData["SuccessMessage"] = "Supplier contract closed successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Delete(int id, int supplierId)
    {
        var result = contracts.Delete(id);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.Error;
            return RedirectToAction(nameof(Details), new { id });
        }
        TempData["SuccessMessage"] = "Supplier contract deleted successfully.";
        return RedirectToAction("Details", "Supplier", new { id = supplierId });
    }

    [HttpGet]
    public async Task<IActionResult> Services(int supplierId, CancellationToken cancellationToken) =>
        Json(await contracts.GetSupplierServicesAsync(supplierId, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> Units(int projectId, CancellationToken cancellationToken) =>
        Json(await contracts.GetProjectUnitsAsync(projectId, cancellationToken));

    [HttpGet]
    public async Task<IActionResult> DownloadAttachment(int id, CancellationToken cancellationToken)
    {
        var key = await contracts.GetAttachmentKeyAsync(id, cancellationToken);
        if (string.IsNullOrWhiteSpace(key)) return NotFound();
        var file = fileStorage.OpenRead(key);
        if (file is null) return NotFound();
        return File(file.Stream, file.ContentType, $"supplier-contract-SC-{id}{Path.GetExtension(file.FileName)}");
    }
}
