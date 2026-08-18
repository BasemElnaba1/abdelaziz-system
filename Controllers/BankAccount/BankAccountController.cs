using HossamFullAuth .Services.Accounts;
using System.Linq;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .ViewModels.Account;

namespace HossamFullAuth .Controllers.BankAccount
{
    [Authorize]
    public class BankAccountController : Controller
    {
        private readonly IBankAccountServiceManager _bankAccountManagerService;

        public BankAccountController(
            IBankAccountServiceManager bankAccountManagerService)
        {
            _bankAccountManagerService = bankAccountManagerService;
        }


        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult GetAll(int id)
        {
            var model = _bankAccountManagerService.GetAccountsPage(id);
            return model == null ? NotFound() : View(model);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create(int id)
        {
            var model = _bankAccountManagerService.BuildCreateViewModel(id);
            return model == null ? NotFound() : View(model);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateBankAccountViewModel viewModel)
        {
            if (ModelState.IsValid)
            {

                if (_bankAccountManagerService.Create(viewModel))
                {
                    return RedirectToAction("GetAll", new {id = viewModel.OwnerId});
                }

                ModelState.AddModelError(nameof(viewModel.AccountName), "The bank account could not be created. Check that the owner exists and the account name is unique.");
            }

            viewModel.OwnerName = _bankAccountManagerService.BuildCreateViewModel(viewModel.OwnerId)?.OwnerName ?? string.Empty;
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

                if (_bankAccountManagerService.Edit(viewModel))
                {
                    return RedirectToAction("GetAll", new { id = viewModel.OwnerId });
                }

                return NotFound();
            }

            viewModel.OwnerName = _bankAccountManagerService.Get(viewModel.Id)?.OwnerName ?? string.Empty;
            return View(viewModel);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Get(int id)
        {
            var bankAccount = _bankAccountManagerService.Get(id);
            if (bankAccount != null)
            {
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
            return Json(_bankAccountManagerService.GetAllAccountsWithSelectedProject(id));
        }
        #endregion


    }
}
