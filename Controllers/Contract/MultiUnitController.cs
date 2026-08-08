using System.Linq;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .Services.Contract;
using HossamFullAuth .Services.MultiUnit;
using HossamFullAuth .ViewModels.MultiUnit;

namespace HossamFullAuth .Controllers.Contract
{
    [Authorize]
    public class MultiUnitController : Controller
    {
        private readonly IMultiUnitManagerService _multiUnitManagerService;
        private readonly IContractManagerService _contractManagerService;

        public MultiUnitController()
        {
            _multiUnitManagerService = new MultiUnitManagerService();
            _contractManagerService=new ContractManagerService();
        }

        #region Action

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Add(int contractId)
        {
            var projectHavingEmptyUnits = _contractManagerService.GetAllProjectHavingEmptyUnits().ToList();

            ViewBag.projects = new SelectList(projectHavingEmptyUnits, "Id", "Name",
                // ReSharper disable once PossibleNullReferenceException
                projectHavingEmptyUnits.FirstOrDefault().Id);
            ViewBag.units =
                new SelectList(
                    // ReSharper disable once PossibleNullReferenceException
                    _contractManagerService.GetAllEmptyUnit(projectHavingEmptyUnits.FirstOrDefault().Id),
                    "Id", "Name");
            return View(new ViewMultiUnitViewModel(){ContractId = contractId});
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Add(ViewMultiUnitViewModel viewModel)
        {
            if (ModelState.IsValid)
            {
                _multiUnitManagerService.CreateNew(viewModel);
                return RedirectToAction("ContractMultiUnit", "Contract", new {id = viewModel.ContractId});

            }

            var projectHavingEmptyUnits = _contractManagerService.GetAllProjectHavingEmptyUnits().ToList();

            ViewBag.projects = new SelectList(projectHavingEmptyUnits, "Id", "Name",
                // ReSharper disable once PossibleNullReferenceException
                projectHavingEmptyUnits.FirstOrDefault().Id);
            ViewBag.units =
                new SelectList(
                    // ReSharper disable once PossibleNullReferenceException
                    _contractManagerService.GetAllEmptyUnit(projectHavingEmptyUnits.FirstOrDefault().Id),
                    "Id", "Name");
            return View(viewModel);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Remove(int id, int contractId)
        {
            _multiUnitManagerService.Delete(id);
            return RedirectToAction("ContractMultiUnit", "Contract", new {id = contractId});
        }

        #endregion

        #region Json

        #endregion

        #region PartialView

        #endregion
    }
}
