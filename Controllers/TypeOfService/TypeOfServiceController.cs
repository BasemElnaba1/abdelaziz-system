using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Security;
using HossamFullAuth.Services.TypeOfService;
using HossamFullAuth.ViewModels.TypeOfService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.TypeOfService;

[Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
public sealed class TypeOfServiceController(ITypeOfServiceManagerService services) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromServices] HossamFullAuth.Data.AppDbContext db,
        [FromServices] HossamFullAuth.Services.Pagination.ListPagination pagination)
    {
        var query = db.TypeOfServices.AsNoTracking().Where(s => !s.IsDeleted);
        var q = pagination.Value("q").ToLower();
        if (q != "") query = query.Where(s => s.Name.ToLower().Contains(q));
        var page = await pagination.ApplyAsync(query.OrderBy(s => s.Name).ThenBy(s => s.Id), HttpContext.RequestAborted);
        return View(await page.Select(s => new ViewTypeOfServiceViewModel { Id = s.Id, Name = s.Name, IsUrgent = s.IsUrgent,
            ActiveSupplierCount = db.SupplierServices.Count(link => !link.IsDeleted && link.TypeOfServiceId == s.Id && !link.Supplier.IsDeleted)
        }).ToListAsync(HttpContext.RequestAborted));
    }

    [HttpGet]
    public IActionResult Create() => View(new CreateTypeOfServiceViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(CreateTypeOfServiceViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        if (!services.CreateNew(model))
        {
            ModelState.AddModelError(nameof(model.Name), "An active service with this name already exists.");
            return View(model);
        }
        TempData["SuccessMessage"] = "Service type created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Edit(int id)
    {
        var model = services.GetById(id);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(int id, EditTypeOfServiceViewModel model)
    {
        if (id != model.Id) return BadRequest();
        if (!ModelState.IsValid) return View(model);
        if (!services.Edit(model))
        {
            ModelState.AddModelError(nameof(model.Name), "The service was not found or the name is already in use.");
            return View(model);
        }
        TempData["SuccessMessage"] = "Service type updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Delete(int id)
    {
        if (!services.DeleteWithSupplierLinks(id)) return NotFound();
        TempData["SuccessMessage"] = "Service type disabled. Historical relationships were preserved.";
        return RedirectToAction(nameof(Index));
    }
}
