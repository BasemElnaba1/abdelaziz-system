using HossamFullAuth .Services.Tenant;
using HossamFullAuth .ViewModels.Tenant;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;

namespace HossamFullAuth .Controllers.Tenant
{
    [Authorize]
    public class TenantController : Controller
    {
        private readonly ITenantManagerService _tenantManagerService;

        public TenantController(ITenantManagerService tenantManagerService)
        {
            _tenantManagerService = tenantManagerService;
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            return View(_tenantManagerService.BuildIndexViewModel());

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
                var result = _tenantManagerService.CreateNew(
                    tenant,
                    Server.MapPath("~/Attachments/Tenant"));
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
        public ActionResult Edit(int id)
        {
            var tenant = _tenantManagerService.Get(id);
            if (tenant != null)
            {
                return View(tenant);
            }

            return RedirectToAction("Create");

        }


        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(EditTenantViewModel tenant)
        {

            if (ModelState.IsValid)
            {
                var result = _tenantManagerService.Edit(
                    tenant,
                    Server.MapPath("~/Attachments/Tenant"));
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

            return RedirectToAction("Create");

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Delete(int id)
        {
            var tenant = _tenantManagerService.Get(id);
            return tenant == null ? RedirectToAction("Index") : View(tenant);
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

        #region Return Json
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        [Compress]
        public ActionResult GetAll()
        {
            return Json(_tenantManagerService.GetAllTenants());
        }
        #endregion

        #region Return PartialView

        #endregion
    }
}
