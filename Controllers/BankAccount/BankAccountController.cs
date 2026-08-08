using HossamFullAuth .Services.Accounts;
using System.Linq;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .ViewModels.Account;
using HossamFullAuth .Services.Project;

namespace HossamFullAuth .Controllers.BankAccount
{
    [Authorize]
    public class BankAccountController : Controller
    {
        private readonly IBankAccountServiceManager _bankAccountManagerService;
        private readonly IProjectManagerService _projectServiceManager;

        public BankAccountController()
        {
            _projectServiceManager = new ProjectManagerService();
            _bankAccountManagerService = new BankAccountServiceManager();
        }


        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult GetAll(int id)
        {
            var accounts = _bankAccountManagerService.GetAllAccountsByOwnerId(id);
            ViewBag.OwnerId = id;
            return View(accounts);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create(int id)
        {
            return View(new CreateBankAccountViewModel() {Id = 0, OwnerId = id, AccountValue = 0});
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateBankAccountViewModel viewModel)
        {
            if (ModelState.IsValid)
            {

                _bankAccountManagerService.Create(viewModel);
                return RedirectToAction("GetAll", new {id = viewModel.OwnerId});
            }

            return View(viewModel);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Edit(int id)
        {
            var bankAccount = _bankAccountManagerService.Get(id);
            if (bankAccount != null)
            {
                return View(bankAccount);

            }

            return RedirectToAction("Index", "Owner", new { });

        }
        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(EditBankAccountViewModel viewModel)
        {
            if (ModelState.IsValid)
            {

                _bankAccountManagerService.Edit(viewModel);
                return RedirectToAction("GetAll", new { id = viewModel.OwnerId });
            }

            return View(viewModel);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Get(int id)
        {
            var bankAccount = _bankAccountManagerService.Get(id);
            if (bankAccount != null)
            {
                ViewBag.viewAccounts = _bankAccountManagerService.GetHistoryFor(id).OrderByDescending(l=>l.Date);
                return View(bankAccount);
            }

            return RedirectToAction("Index", "Owner", new { });

        }

        #endregion

        #region PartialView

        #endregion

        #region Return Json

        [HttpGet]
        public JsonResult GetAllAccounts()
        {
            return Json(_bankAccountManagerService.GetAllAccounts());
        }

        public JsonResult GetAllAccountsWithSelectedProject(int id)
        {
            var data = _bankAccountManagerService.GetAllAccounts();
            var selectedProjectAcc = _projectServiceManager.Get(id).BankAccountId;
            data.FirstOrDefault(n => n.Id == selectedProjectAcc).Selected = true;
            return Json(data);
        }
        #endregion


    }
}