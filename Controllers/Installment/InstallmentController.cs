using System;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .Models.Enums;
using HossamFullAuth .Services.Accounts;
using HossamFullAuth .Services.Installment;
using HossamFullAuth .ViewModels.Installment;

namespace HossamFullAuth .Controllers.Installment
{
    [Authorize]
    public class InstallmentController : Controller
    {
        private readonly IBankAccountServiceManager _bankAccountServiceManager;
        private readonly IInstallmentManagerService _installmentManagerService;

        public InstallmentController()
        {
            _installmentManagerService = new InstallmentManagerService();
            _bankAccountServiceManager = new BankAccountServiceManager();
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            ViewBag.accounts = _bankAccountServiceManager.GetAllAccountsIncludeOwner();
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
            var obj = _installmentManagerService.GetIncludeAll(id);
            if (obj != null && obj.State == InstallmentState.Clear)
            {
                ViewBag.bankAccounts =
                    new SelectList(_bankAccountServiceManager.GetAllAccountsByOwnerId(obj.Investment.OwnerId), "Id",
                        "AccountName", obj.BankAccountsId);
                return View(obj);
            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(ViewInstallmentViewModel installment)
        {
            if (ModelState.IsValid && _installmentManagerService.Check(installment.Id, installment.BankAccountsId))
            {
                _installmentManagerService.Edit(installment, Server.MapPath("~/Attachments/Investment"));
                return RedirectToAction("Get", new { id = installment.Id });
            }

            return RedirectToAction("pay", new { id = installment.Id });
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Pay(int id)
        {
            var obj = _installmentManagerService.GetIncludeAll(id);
            if (obj != null && obj.State == InstallmentState.Pending)
            {
                ViewBag.bankAccounts =
                    new SelectList(_bankAccountServiceManager.GetAllAccountsByOwnerId(obj.Investment.OwnerId), "Id",
                        "AccountName", obj.BankAccountsId);
                return View(obj);
            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Pay(ViewInstallmentViewModel installment)
        {
            if (ModelState.IsValid && _installmentManagerService.Check(installment.Id, installment.BankAccountsId))
            {
                _installmentManagerService.Pay(installment, Server.MapPath("~/Attachments/Investment"));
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