using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .Services.TaxPayment;
using HossamFullAuth .Services.TaxSetting;
using HossamFullAuth .ViewModels.TaxPayment;
using HossamFullAuth .ViewModels.TaxSetting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace HossamFullAuth .Controllers.Taxes
{
    // Legacy MVC5 UI is incomplete; keep this module outside the active route surface.
    [NonController]
    [Authorize]

    public class TaxesController : Controller
    {
        private readonly ITaxSettingManagerService _taxSettingManagerService;
        private readonly ITaxPaymentManagerService _taxPaymentManagerService;

        public TaxesController(
            ITaxSettingManagerService taxSettingManagerService,
            ITaxPaymentManagerService taxPaymentManagerService)
        {
            _taxSettingManagerService = taxSettingManagerService;
            _taxPaymentManagerService = taxPaymentManagerService;
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index(int id)
        {
            var list = _taxSettingManagerService.GetAllTaxSettings(id);
            ViewBag.OwnerId = id;
            return View(list);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]

        public ActionResult Create(int id)
        {
            return View(new CreateTaxSettingViewModel() {Id = 0, OwnerId = id, From = DateTime.Now, To = DateTime.Now});
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]

        public ActionResult Create(CreateTaxSettingViewModel viewModel)
        {
            if (ModelState.IsValid && _taxSettingManagerService.CreateNew(viewModel))
            {
                return RedirectToAction("Index", new {id = viewModel.OwnerId});
            }

            if (ModelState.IsValid)
                ModelState.AddModelError(string.Empty, "The tax period is invalid or overlaps an existing period.");

            return View(viewModel);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]

        public ActionResult Edit(int id)
        {
            var tax = _taxSettingManagerService.Get(id);
            return tax == null ? NotFound() : View(tax);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]

        public ActionResult Edit(EditTaxSettingViewModel viewModel)
        {
            if (ModelState.IsValid && _taxSettingManagerService.Edit(viewModel))
            {
                return RedirectToAction("Index", new {id = viewModel.OwnerId});
            }

            if (ModelState.IsValid)
                ModelState.AddModelError(string.Empty, "The tax period is invalid.");

            return View(viewModel);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]

        public ActionResult Delete(int id, int ownerId)
        {
            if (id != 0 && ownerId != 0)
            {
                _taxSettingManagerService.Delete(id);

            }

            return RedirectToAction("Index", new {id = ownerId});
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Pay(int id)
        {
            var tax = _taxPaymentManagerService.GetPayable(id);
            return tax == null ? RedirectToAction("Index", "Home") : View(tax);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Pay(EditTaxPaymentViewModel model)
        {
            if (ModelState.IsValid)
            {
                if (_taxPaymentManagerService.Pay(model, Server.MapPath("~/Attachments/Taxes")))
                    return RedirectToAction("Index", controllerName: "Home");
                return NotFound();
            }

            return View(model);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult GetAllTaxByOwner(int id)
        {
            var taxes = _taxPaymentManagerService.GetAllTaxPaymentsByOwner(id);
            return View(taxes);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Get(int id)
        {
            var tax = _taxPaymentManagerService.Get(id);
            return tax == null ? NotFound() : View(tax);
        }
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult AddAttachment(int id)
        {
            var tax = _taxPaymentManagerService.Get(id);
            return tax == null ? NotFound() : View(tax);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        public ActionResult AddAttachment(EditTaxPaymentViewModel model)
        {
            if (ModelState.IsValid)
            {
                if (_taxPaymentManagerService.AddAttachment(model, Server.MapPath("~/Attachments/Taxes")))
                    return RedirectToAction("GetAllTaxByOwner", new {id = model.OwnerId});
                return NotFound();
            }

            return View(model);
        }
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult EditDate(int id)
        {
            var tax = _taxPaymentManagerService.Get(id);
            return tax == null ? NotFound() : View(tax);
        }
        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult EditDate(EditTaxPaymentViewModel model)
        {
            if (ModelState.IsValid)
            {
                if (_taxPaymentManagerService.EditDate(model))
                    return RedirectToAction("GetAllTaxByOwner", new { id = model.OwnerId });
                return NotFound();
            }

            return View(model);
        }
        #endregion

        #region PartialView

        #endregion

        #region Json

        #endregion



    }
}
