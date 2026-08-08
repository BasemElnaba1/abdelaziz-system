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
    [Authorize]

    public class TaxesController : Controller
    {
        private readonly ITaxSettingManagerService _taxSettingManagerService;
        private readonly ITaxPaymentManagerService _taxPaymentManagerService;

        public TaxesController()
        {
            _taxSettingManagerService = new TaxSettingsManagerService();
            _taxPaymentManagerService = new TaxPaymentManagerService();
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index(int id)
        {
            var list = _taxSettingManagerService.GetAllTaxSettings(id).OrderBy(l => l.From);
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
            if (ModelState.IsValid && viewModel.From < viewModel.To)
            {
                _taxSettingManagerService.CreateNew(viewModel);
                return RedirectToAction("Index", new {id = viewModel.OwnerId});
            }

            return View(viewModel);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]

        public ActionResult Edit(int id)
        {
            return View(_taxSettingManagerService.Get(id));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]

        public ActionResult Edit(EditTaxSettingViewModel viewModel)
        {
            if (ModelState.IsValid && viewModel.From < viewModel.To)
            {
                _taxSettingManagerService.Edit(viewModel);
                return RedirectToAction("Index", new {id = viewModel.OwnerId});
            }

            return View(viewModel);
        }

        [HttpGet]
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
            var tax = _taxPaymentManagerService.Get(id);
            if (tax != null && tax.IsPay == false)
            {
                return View(tax);
            }
            //_taxPaymentManagerService.PayTax(id);

            return RedirectToAction("Index", "Home");
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Pay(EditTaxPaymentViewModel model)
        {
            if (ModelState.IsValid)
            {
                _taxPaymentManagerService.Pay(model, Server.MapPath("~/Attachments/Taxes"));
                return RedirectToAction("Index", controllerName: "Home");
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
            return View(_taxPaymentManagerService.Get(id));
        }
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult AddAttachment(int id)
        {
            return View(_taxPaymentManagerService.Get(id));
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        public ActionResult AddAttachment(EditTaxPaymentViewModel model)
        {
            if (ModelState.IsValid)
            {
                _taxPaymentManagerService.AddAttachment(model, Server.MapPath("~/Attachments/Taxes"));
                return RedirectToAction("GetAllTaxByOwner", new {id = model.OwnerId});
            }

            return View(model);
        }
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult EditDate(int id)
        {
            return View(_taxPaymentManagerService.Get(id));
        }
        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult EditDate(EditTaxPaymentViewModel model)
        {
            if (ModelState.IsValid)
            {
                _taxPaymentManagerService.EditDate(model);
                return RedirectToAction("GetAllTaxByOwner", new { id = model.OwnerId });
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