using Microsoft.AspNetCore.Mvc;
using HossamFullAuth .Models;
using HossamFullAuth .Services.MultiUnit;
using HossamFullAuth .ViewModels.MultiUnit;

namespace HossamFullAuth .Controllers.Contract
{
    // The multi-unit editor has no migrated Razor workflow yet.
    [NonController]
    [Authorize]
    public class MultiUnitController : Controller
    {
        private readonly IMultiUnitManagerService _multiUnitManagerService;

        public MultiUnitController(IMultiUnitManagerService multiUnitManagerService)
        {
            _multiUnitManagerService = multiUnitManagerService;
        }

        #region Action

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Add(int contractId)
        {
            var model = _multiUnitManagerService.BuildAddViewModel(contractId);
            return model == null ? NotFound() : View(model);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Add(ViewMultiUnitViewModel viewModel)
        {
            if (ModelState.IsValid)
            {
                var result = _multiUnitManagerService.CreateNew(viewModel);
                if (result.Succeeded)
                {
                    return RedirectToAction("ContractMultiUnit", "Contract", new {id = result.ContractId});
                }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(error.Field, error.Message);
                }

            }

            _multiUnitManagerService.PrepareAddViewModel(viewModel);
            return View(viewModel);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Remove(int id, int contractId)
        {
            var result = _multiUnitManagerService.Delete(id);
            return RedirectToAction("ContractMultiUnit", "Contract", new
            {
                id = result.ContractId ?? contractId
            });
        }

        #endregion

        #region Json

        #endregion

        #region PartialView

        #endregion
    }
}
