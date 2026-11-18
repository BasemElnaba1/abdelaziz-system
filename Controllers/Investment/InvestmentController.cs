using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .Services.Investment;
using HossamFullAuth .ViewModels.Investment;

namespace HossamFullAuth .Controllers.Investment
{
    // Requires the later legacy upload/view migration before it can be safely exposed.
    [NonController]
    [Authorize]
    public class InvestmentController : Controller
    {
        private readonly IInvestmentManagerService _investmentManagerService;

        public InvestmentController(IInvestmentManagerService investmentManagerService)
        {
            _investmentManagerService = investmentManagerService;

        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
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
            var model = _investmentManagerService.BuildCreateViewModel();
            return model == null ? RedirectToAction("Create", "Owner") : View(model);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateInvestmentViewModel viewModel)
        {
            if (ModelState.IsValid)
            {
                var result = _investmentManagerService.CreateNew(
                    viewModel,
                    new InvestmentInstallmentSubmission(
                        Request.Form["Installments.Date"].ToString().Split(','),
                        Request.Form["Installments.Amount"].ToString().Split(',')));
                if (result.Succeeded)
                {
                    return RedirectToAction("Index");
                }

                foreach (var error in result.Errors)
                    ModelState.AddModelError(error.Key, error.Value);
            }
            _investmentManagerService.PrepareCreateViewModel(viewModel);
            return View(viewModel);
        }

        #endregion

        #region PartialView

        #endregion

        #region Json

        #endregion
    }
}
