using HossamFullAuth .Services.Tenant;
using HossamFullAuth.Services.Email;
using HossamFullAuth .ViewModels.Tenant;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;

namespace HossamFullAuth .Controllers.Tenant
{
    [Authorize]
    public class TenantController : Controller
    {
        private readonly ITenantManagerService _tenantManagerService;
        private readonly ITenantIdentityLinkService _tenantIdentityLinkService;
        private readonly ITenantEmailService _tenantEmailService;

        public TenantController(
            ITenantManagerService tenantManagerService,
            ITenantIdentityLinkService tenantIdentityLinkService,
            ITenantEmailService tenantEmailService)
        {
            _tenantManagerService = tenantManagerService;
            _tenantIdentityLinkService = tenantIdentityLinkService;
            _tenantEmailService = tenantEmailService;
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> Index([FromServices] HossamFullAuth.Services.Pagination.CatalogIndexQuery lists)
        {
            var model = await lists.TenantsAsync(HttpContext.RequestAborted);
            return model == null ? NotFound() : View(model);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> PortalAccess()
        {
            return View(await _tenantIdentityLinkService.GetPortalAccessAccountsAsync(
                HttpContext.RequestAborted));
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> PortalAccessReview(string applicationUserId, int? tenantId = null)
        {
            var model = await _tenantIdentityLinkService.GetPortalAccessReviewAsync(
                applicationUserId,
                tenantId,
                HttpContext.RequestAborted);
            return model == null
                ? NotFound()
                : PartialView("Components/_PortalAccessReview", model);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> ApprovePortalAccess(string applicationUserId, int tenantId)
        {
            var result = await _tenantIdentityLinkService.ApprovePortalAccessAsync(
                applicationUserId,
                tenantId,
                HttpContext.RequestAborted);
            return await PortalAccessDecisionResponse(
                result,
                applicationUserId,
                "Portal access approved.");
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> RejectPortalAccess(string applicationUserId)
        {
            var result = await _tenantIdentityLinkService.RejectPortalAccessAsync(
                applicationUserId,
                HttpContext.RequestAborted);
            return await PortalAccessDecisionResponse(
                result,
                applicationUserId,
                "Portal access rejected.");
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create()
        {
            return View(new CreateTenantViewModel());

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateTenantViewModel tenant)
        {

            if (ModelState.IsValid)
            {
                var result = _tenantManagerService.CreateNew(tenant);
                if (result.Succeeded)
                {
                    if (IsModalRequest())
                    {
                        return Json(new { tenantId = result.TenantId, tenantName = tenant.Name });
                    }

                    return RedirectToAction("Index");
                }

                AddOperationErrors(result);
            }

            if (IsModalRequest())
            {
                Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
                return PartialView("Components/_TenantCreateModalForm", tenant);
            }

            return View(tenant);

        }


        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Edit(int id)
        {
            var tenant = _tenantManagerService.Get(id);
            if (tenant != null)
            {
                return View(tenant);
            }

            return NotFound();

        }


        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(EditTenantViewModel tenant)
        {

            if (ModelState.IsValid)
            {
                var result = _tenantManagerService.Edit(tenant);
                if (result.Succeeded)
                {
                    return RedirectToAction("Index");
                }

                AddOperationErrors(result);
            }

            return View(tenant);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Get(int id)
        {
            var tenant = _tenantManagerService.Get(id);
            if (tenant != null)
            {
                return View(tenant);
            }

            return NotFound();

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> SendEmail(
            SendTenantEmailViewModel model,
            CancellationToken cancellationToken)
        {
            var redirect = model.ContractId.HasValue
                ? RedirectToAction("Get", "Contract", new { id = model.ContractId.Value })
                : RedirectToAction(nameof(Get), new { id = model.TenantId });

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = string.Join(" ", ModelState.Values
                    .SelectMany(value => value.Errors)
                    .Select(error => error.ErrorMessage)
                    .Where(message => !string.IsNullOrWhiteSpace(message)));
                return redirect;
            }

            var result = await _tenantEmailService.SendAsync(
                model.TenantId,
                model.ContractId,
                model.Subject,
                model.Message,
                cancellationToken);
            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return redirect;
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> LinkIdentity(int id, string? applicationUserId = null)
        {
            var model = await _tenantIdentityLinkService.GetLinkModelAsync(
                id,
                HttpContext.RequestAborted);
            if (model == null)
            {
                return NotFound();
            }

            if (!string.IsNullOrWhiteSpace(applicationUserId)
                && model.Candidates.Any(candidate =>
                    string.Equals(
                        candidate.ApplicationUserId,
                        applicationUserId,
                        StringComparison.Ordinal)))
            {
                model.ApplicationUserId = applicationUserId;
            }

            return View(model);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> LinkIdentity(TenantIdentityLinkViewModel model)
        {
            if (ModelState.IsValid)
            {
                var result = await _tenantIdentityLinkService.LinkAsync(
                    model.TenantId,
                    model.ApplicationUserId,
                    HttpContext.RequestAborted);
                if (result.Succeeded)
                {
                    TempData["TenantIdentityLinkSuccess"] =
                        "The existing Identity user is now linked to this tenant.";
                    return RedirectToAction(nameof(Get), new { id = model.TenantId });
                }

                AddOperationErrors(result);
            }

            var refreshed = await _tenantIdentityLinkService.GetLinkModelAsync(
                model.TenantId,
                HttpContext.RequestAborted);
            if (refreshed == null)
            {
                return NotFound();
            }

            refreshed.ApplicationUserId = model.ApplicationUserId;
            return View(refreshed);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Delete(int id)
        {
            var tenant = _tenantManagerService.Get(id);
            return tenant == null ? NotFound() : View(tenant);
        }

        [HttpPost]
        [ActionName("Delete")]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteConfirmed(int id)
        {
            if (_tenantManagerService.Delete(id))
            {
                return RedirectToAction("Index");
            }

            var tenant = _tenantManagerService.Get(id);
            if (tenant == null)
            {
                return RedirectToAction("Index");
            }

            ModelState.AddModelError(string.Empty,
                "This tenant cannot be deleted while active contracts or related records exist.");
            return View("Delete", tenant);
        }

        #endregion

        private void AddOperationErrors(TenantOperationResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(error.Field, error.Message);
            }
        }

        private bool IsModalRequest() =>
            string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

        private async Task<ActionResult> PortalAccessDecisionResponse(
            TenantOperationResult result,
            string applicationUserId,
            string successMessage)
        {
            if (!IsModalRequest())
            {
                TempData[result.Succeeded ? "PortalAccessSuccess" : "PortalAccessError"] =
                    result.Succeeded
                        ? successMessage
                        : string.Join(" ", result.Errors.Select(error => error.Message));
                return RedirectToAction(nameof(PortalAccess));
            }

            if (!result.Succeeded)
            {
                Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
                return Json(new
                {
                    message = string.Join(" ", result.Errors.Select(error => error.Message))
                });
            }

            var account = await _tenantIdentityLinkService.GetPortalAccessAccountAsync(
                applicationUserId,
                HttpContext.RequestAborted);
            if (account == null)
            {
                return NotFound();
            }

            Response.Headers["X-Portal-Access-Message"] = successMessage;
            return PartialView("Components/_PortalAccessRow", account);
        }

        #region Return Json
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        [Compress]
        public async Task<JsonResult> GetAll(
            [FromServices] HossamFullAuth.Services.Pagination.CatalogIndexQuery lists,
            [FromServices] HossamFullAuth.Services.Pagination.ListPagination pagination,
            CancellationToken cancellationToken)
        {
            var result = await lists.TenantsAsync(cancellationToken);
            return Json(new { Items = result.Tenants, pagination.Model!.CurrentPage,
                pagination.Model.PageSize, pagination.Model.TotalRecords, pagination.Model.TotalPages });
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        [Compress]
        public JsonResult Options()
        {
            var tenants = _tenantManagerService.GetAllTenants()
                .OrderBy(tenant => tenant.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(tenant => tenant.Id)
                .Select(tenant => new { id = tenant.Id, name = tenant.Name, phoneNo = tenant.PhoneNo })
                .ToList();
            return Json(tenants);
        }
        #endregion

        #region Return PartialView

        #endregion
    }
}
