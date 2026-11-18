using System;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .Models.Enums;
using HossamFullAuth .Services.Accounts;
using HossamFullAuth .Services.Installment;
using HossamFullAuth .ViewModels.Installment;

namespace HossamFullAuth .Controllers.Installment
{
    // Requires the later legacy upload/view migration before it can be safely exposed.
    [NonController]
    [Authorize]
    public class InstallmentController : Controller
    {
        private readonly IInstallmentManagerService _installmentManagerService;

        public InstallmentController(IInstallmentManagerService installmentManagerService)
        {
            _installmentManagerService = installmentManagerService;
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            return View(_installmentManagerService.GetAllInstallments());
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Get(int id)
        {
            var obj = _installmentManagerService.GetIncludeAll(id);
            if (obj != null)
            {
                return View(obj);
            }

            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Edit(int id)
        {
            var model = _installmentManagerService.GetForEdit(id);
            return model == null ? RedirectToAction("Index") : View(model);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(ViewInstallmentViewModel installment)
        {
            if (ModelState.IsValid && _installmentManagerService.Edit(installment, Server.MapPath("~/Attachments/Investment")))
            {
                return RedirectToAction("Get", new { id = installment.Id });
            }

            return RedirectToAction("pay", new { id = installment.Id });
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Pay(int id)
        {
            var model = _installmentManagerService.GetForPayment(id);
            return model == null ? RedirectToAction("Index") : View(model);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Pay(ViewInstallmentViewModel installment)
        {
            if (ModelState.IsValid && _installmentManagerService.Pay(installment, Server.MapPath("~/Attachments/Investment")))
            {
                return RedirectToAction("Get", new {id = installment.Id});
            }

            return RedirectToAction("pay", new {id = installment.Id});
        }

        #endregion

        #region PartialView

        #endregion

        #region Json

        [HttpGet]
        [Compress]
        public ActionResult GetAll()
        {
            var listOfInstallment = _installmentManagerService.GetAllInstallmentsToJson();
            return Json(listOfInstallment);
        }

        #endregion

    }
}
