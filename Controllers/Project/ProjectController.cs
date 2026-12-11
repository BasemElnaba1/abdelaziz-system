using HossamFullAuth .Services.Project;
using HossamFullAuth.Services.Email;
using HossamFullAuth .ViewModels.Project;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth.Security;

namespace HossamFullAuth .Controllers.Project
{
    [Authorize(Roles = RoleName.All)]
    public class ProjectController : Controller
    {
        private readonly IProjectManagerService _projectManagerService;
        private readonly ITenantEmailService _tenantEmailService;

        public ProjectController(
            IProjectManagerService projectManagerService,
            ITenantEmailService tenantEmailService)
        {
            _projectManagerService = projectManagerService;
            _tenantEmailService = tenantEmailService;
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> Index([FromServices] HossamFullAuth.Services.Pagination.CatalogIndexQuery lists)
        {
            var model = await lists.ProjectsAsync(HttpContext.RequestAborted);
            return model == null ? NotFound() : View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Image(int id,
            [FromServices] HossamFullAuth.Data.AppDbContext db,
            [FromServices] HossamFullAuth.Services.FileStorage.IFileStorageService files)
        {
            var key = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleOrDefaultAsync(
                db.Projects.Where(p => p.Id == id && !p.IsDeleted).Select(p => p.ImagePath), HttpContext.RequestAborted);
            if (string.IsNullOrWhiteSpace(key)) return NotFound();
            var image = files.OpenRead(key);
            if (image == null) return NotFound();
            Response.Headers.CacheControl = "private, no-cache";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(image.Stream, image.ContentType);
        }

        #region Actions

        [HttpGet]
        [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
        public ActionResult Create()
        {
            return View(_projectManagerService.BuildCreateViewModel());
        }


        [HttpPost]
        [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateProjectViewModel project)
        {
            if (ModelState.IsValid)
            {
                var result = _projectManagerService.CreateNew(project);
                if (result.Succeeded)
                {
                    return RedirectToAction("Index");
                }
                AddOperationErrors(result);
            }

            _projectManagerService.PrepareCreateViewModel(project);
            return View(project);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Edit(int id)
        {
            var project = _projectManagerService.GetForEdit(id);
            if (project != null)
            {
                _projectManagerService.PrepareEditViewModel(project);
                return View(project);
            }

            return NotFound();
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(EditProjectViewModel project)
        {
            if (ModelState.IsValid)
            {
                var result = _projectManagerService.Edit(project);
                if (result.Succeeded)
                {
                    return RedirectToAction("Index");
                }
                AddOperationErrors(result);
            }

            _projectManagerService.PrepareEditViewModel(project);
            return View(project);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> Get(
            int id,
            [FromServices] HossamFullAuth.Services.Unit.IUnitOccupancySyncService occupancySync,
            [FromServices] HossamFullAuth.Services.Accounts.IPropertyBankAccountService propertyBankAccountService)
        {
            await occupancySync.ReleaseExpiredUnitsAsync(HttpContext.RequestAborted);
            var project = _projectManagerService.Get(id);
            if (project != null)
            {
                ViewBag.PropertyAccountsReport = await propertyBankAccountService.GetAccountsReportAsync(
                    projectId: id, cancellationToken: HttpContext.RequestAborted);
                return View(project);
            }

            return NotFound();

        }

        [HttpPost]
        [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> AddPropertyBankAccount(
            int projectId,
            HossamFullAuth.Models.Enums.PropertyAccountType accountType,
            string? bankName,
            string? accountName,
            string? accountNumberOrIban,
            string? branch,
            bool isDefault,
            decimal openingBalance,
            [FromServices] HossamFullAuth.Services.Accounts.IPropertyBankAccountService propertyBankAccountService)
        {
            var result = await propertyBankAccountService.AddAccountAsync(
                projectId,
                bankName ?? string.Empty,
                accountName ?? string.Empty,
                accountNumberOrIban ?? string.Empty,
                branch ?? string.Empty,
                isDefault,
                openingBalance,
                accountType,
                HttpContext.RequestAborted);
            if (!result.Succeeded)
                TempData["PropertyBankAccountError"] = result.Error;
            else
                TempData["PropertyBankAccountSuccess"] = accountType == HossamFullAuth.Models.Enums.PropertyAccountType.Cash
                    ? "Property cash account added."
                    : "Property bank account added.";
            return RedirectToAction(nameof(Get), new { id = projectId });
        }

        [HttpPost]
        [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> SetDefaultPropertyBankAccount(
            int projectId,
            int propertyBankAccountId,
            [FromServices] HossamFullAuth.Services.Accounts.IPropertyBankAccountService propertyBankAccountService)
        {
            var result = await propertyBankAccountService.SetDefaultAsync(
                projectId, propertyBankAccountId, HttpContext.RequestAborted);
            if (!result.Succeeded)
                TempData["PropertyBankAccountError"] = result.Error;
            return RedirectToAction(nameof(Get), new { id = projectId });
        }

        [HttpPost]
        [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> TogglePropertyBankAccount(
            int projectId,
            int propertyBankAccountId,
            bool isActive,
            [FromServices] HossamFullAuth.Services.Accounts.IPropertyBankAccountService propertyBankAccountService)
        {
            var result = await propertyBankAccountService.SetActiveAsync(
                projectId, propertyBankAccountId, isActive, HttpContext.RequestAborted);
            if (!result.Succeeded)
                TempData["PropertyBankAccountError"] = result.Error;
            return RedirectToAction(nameof(Get), new { id = projectId });
        }

        [HttpGet]
        [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
        public async Task<ActionResult> EmailResidents(
            int? propertyId,
            CancellationToken cancellationToken)
        {
            var properties = _projectManagerService.GetAllProjects()
                .OrderBy(project => project.Name)
                .ToList();
            if (properties.Count == 0)
                return NotFound();

            var selectedPropertyId = propertyId ?? properties[0].Id;
            var model = new PropertyBroadcastEmailViewModel
            {
                PropertyId = selectedPropertyId,
                PropertyOptions = properties
            };
            return await PopulateBroadcastPreviewAsync(model, cancellationToken)
                ? View(model)
                : NotFound();
        }

        [HttpPost]
        [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> EmailResidents(
            PropertyBroadcastEmailViewModel model,
            CancellationToken cancellationToken)
        {
            if (!await PopulateBroadcastPreviewAsync(model, cancellationToken))
                return NotFound();

            if (!ModelState.IsValid)
                return View(model);

            var result = await _tenantEmailService.SendPropertyBroadcastAsync(
                model.PropertyId,
                model.Subject,
                model.Message,
                cancellationToken);
            TempData["BroadcastResult"] =
                $"Sent {result.Sent} / Failed {result.Failed} / Skipped {result.Skipped}";
            TempData["BroadcastSucceeded"] = result.Failed == 0;
            return RedirectToAction(nameof(EmailResidents), new { propertyId = model.PropertyId });
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Delete(int id)
        {
            var project = _projectManagerService.Get(id);
            if (project != null)
            {
                return View(project);
            }

            return NotFound();
        }

        [HttpPost]
        [ActionName("Delete")]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteConfirmed(int id)
        {
            if (_projectManagerService.Delete(id))
            {
                return RedirectToAction("Index");
            }

            var project = _projectManagerService.Get(id);
            if (project == null)
            {
                return RedirectToAction("Index");
            }

            ModelState.AddModelError(string.Empty,
                "This property cannot be deleted while it has linked units or other records.");
            return View("Delete", project);

        }

        #endregion

        private void AddOperationErrors(ProjectOperationResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(error.Field, error.Message);
            }
        }

        private async Task<bool> PopulateBroadcastPreviewAsync(
            PropertyBroadcastEmailViewModel model,
            CancellationToken cancellationToken)
        {
            model.PropertyOptions = _projectManagerService.GetAllProjects()
                .OrderBy(project => project.Name)
                .ToList();
            var preview = await _tenantEmailService.GetPropertyBroadcastPreviewAsync(
                model.PropertyId,
                cancellationToken);
            if (preview == null)
                return false;

            model.PropertyName = preview.PropertyName;
            model.SkippedCount = preview.Skipped;
            model.Recipients = preview.Recipients
                .Select(recipient => new PropertyBroadcastRecipientViewModel(
                    recipient.TenantName,
                    recipient.Email,
                    recipient.UnitNumber))
                .ToList();
            return true;
        }

        #region Return Json
        [HttpGet]
        public async Task<JsonResult> GetAllProject(
            [FromServices] HossamFullAuth.Services.Pagination.CatalogIndexQuery lists,
            [FromServices] HossamFullAuth.Services.Pagination.ListPagination pagination,
            CancellationToken cancellationToken)
        {
            var result = await lists.ProjectsAsync(cancellationToken);
            return Json(new { Items = result.Projects, pagination.Model!.CurrentPage,
                pagination.Model.PageSize, pagination.Model.TotalRecords, pagination.Model.TotalPages });
        }
        #endregion

    }
}
