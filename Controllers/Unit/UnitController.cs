using HossamFullAuth .Services.Unit;
using HossamFullAuth .ViewModels.Unit;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;

namespace HossamFullAuth .Controllers.Unit
{
    [Authorize(Roles = RoleName.All)]
    public class UnitController : Controller
    {
        private readonly IUnitManagerService _unitManagerService;

        public UnitController(IUnitManagerService unitManagerService)
        {
            _unitManagerService = unitManagerService;
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index(int? propertyId)
        {
            var model = _unitManagerService.BuildIndexViewModel(propertyId);
            return model == null ? RedirectToAction("Index") : View(model);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create(int? propertyId)
        {
            var model = _unitManagerService.BuildCreateViewModel(propertyId);
            if (model == null)
            {
                return RedirectToRoute(new {controller = "Project", action = "Create"});
            }

            return View(model);

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateUnitViewModel unit)
        {
            if (ModelState.IsValid)
            {
                var result = _unitManagerService.CreateNew(unit);
                if (result.Succeeded)
                {
                    return RedirectToAction("Index", new {propertyId = unit.ProjectId});
                }

                AddOperationErrors(result);
            }

            _unitManagerService.PrepareCreateViewModel(unit);
            return View(unit);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Edit(int id)
        {
            var unit = _unitManagerService.Get(id);
            if (unit != null)
            {
                return View(unit);
            }

            return RedirectToAction("Create");


        }


        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(EditUnitViewModel unit)
        {

            if (ModelState.IsValid)
            {
                var result = _unitManagerService.Edit(unit);
                if (result.Succeeded)
                {
                    return RedirectToAction("Get", new {id = unit.Id});
                }

                AddOperationErrors(result);
            }

            unit.Project = _unitManagerService.Get(unit.Id)?.Project;
            return View(unit);

        }


        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Get(int id)
        {
            var unit = _unitManagerService.Get(id);
            if (unit != null)
            {
                return View(unit);
            }

            return RedirectToAction("Create");
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Delete(int id)
        {
            var unit = _unitManagerService.Get(id);
            if (unit != null)
            {
                return View(unit);
            }

            return RedirectToAction("Index", "Project");
        }

        [HttpPost]
        [ActionName("Delete")]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteConfirmed(int id)
        {
            var unit = _unitManagerService.Get(id);
            if (unit == null)
            {
                return RedirectToAction("Index", "Project");
            }

            if (_unitManagerService.Delete(id))
            {
                return RedirectToAction("Index", new {propertyId = unit.ProjectId});
            }

            ModelState.AddModelError(string.Empty,
                "This unit cannot be deleted while it is occupied or has linked records.");
            return View("Delete", unit);

        }



        #endregion

        #region Return Json
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        [Compress]
        public ActionResult GetAll()
        {
            return Json(_unitManagerService.GetAllUnits());
        }
        #endregion

        #region Return PartialView

        [HttpGet]
        public ActionResult UnitHistory(int id)
        {
            if (id != 0)
            {

                return PartialView("UnitHistory", _unitManagerService.GetUnitHistory(id));
            }

            return NotFound();
        }
        [HttpGet]
        public ActionResult GetProjectDetails()
        {
            var options = _unitManagerService.BuildProjectDetailsOptions();
            ViewBag.owners = new SelectList(options.Owners, "Id", "Name");
            ViewBag.projects = new SelectList(options.Projects, "Id", "Name");
            ViewBag.bankAccounts = new SelectList(options.BankAccounts, "Id", "AccountName");
            return PartialView("_ProjectDetailsPartialView");
        }

        [HttpGet]
        public ActionResult GetUnitDetails()
        {

            ViewBag.projects = new SelectList(_unitManagerService.GetAllProjects(), "Id", "Name");
            return PartialView("_UnitDetailsPartialView");
        }

        #endregion

        private void AddOperationErrors(UnitOperationResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(error.Field, error.Message);
            }
        }
    }
}
