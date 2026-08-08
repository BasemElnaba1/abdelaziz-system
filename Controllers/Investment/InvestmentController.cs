using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .Models.Enums;
using HossamFullAuth .Services.Accounts;
using HossamFullAuth .Services.Investment;
using HossamFullAuth .Services.Project;
using HossamFullAuth .ViewModels.Installment;
using HossamFullAuth .ViewModels.Investment;

namespace HossamFullAuth .Controllers.Investment
{
    [Authorize]
    public class InvestmentController : Controller
    {
        private readonly IBankAccountServiceManager _bankAccountServiceManager;
        private readonly IInvestmentManagerService _investmentManagerService;
        private readonly IProjectManagerService _projectManagerService;

        public InvestmentController()
        {
            _investmentManagerService = new InvestmentManagerService();
            _bankAccountServiceManager = new BankAccountServiceManager();
            _projectManagerService = new ProjectManagerService();

        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            ViewBag.accounts = _bankAccountServiceManager.GetAllAccountsIncludeOwner();
            return View(_investmentManagerService.GetAllInvestments());
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Get(int id)
        {
            var obj = _investmentManagerService.GetIncludeAll(id);
            if (obj != null)
            {
                return View(obj);
            }

            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create()
        {
            if (_projectManagerService.GetAllOwners().Count > 0)
            {

                var owners = _projectManagerService.GetAllOwners();
                ViewBag.owners = new SelectList(owners, "Id", "Name");
                ViewBag.bankAccounts = new SelectList(
                    _projectManagerService.GetBankAccountsByOwnersId(owners.FirstOrDefault().Id),
                    "Id", "AccountName");
                return View();
            }

            return RedirectToAction("Create", "Owner");
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateInvestmentViewModel viewModel)
        {
            if (ModelState.IsValid)
            {
                var tempDate = Request.Form["Installments.Date"].ToString().Split(',');
                var tempAmount = Request.Form["Installments.Amount"].ToString().Split(',');
                viewModel.Installments=new List<ViewInstallmentViewModel>();
                for (int i = 0; i < viewModel.NoOfInstallments; i++)
                {
                    viewModel.Installments.Add(new ViewInstallmentViewModel()
                    {
                        Id = 0,
                        Date = DateTime.Parse(tempDate[i]),
                        State = InstallmentState.Pending,
                        BankAccountsId = viewModel.BankAccountsId,
                        Amount = decimal.Parse(tempAmount[i]),
                        InvestmentId = 0
                    });
                }

                _investmentManagerService.CreateNew(viewModel);
                return RedirectToAction("Index");
            }
                var owners = _projectManagerService.GetAllOwners();
            ViewBag.owners = new SelectList(owners, "Id", "Name");
            ViewBag.bankAccounts = new SelectList(
                _projectManagerService.GetBankAccountsByOwnersId(owners.FirstOrDefault().Id),
                "Id", "AccountName");
            return View(viewModel);
        }

        #endregion

        #region PartialView

        #endregion

        #region Json

        #endregion
    }
}
