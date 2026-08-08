using System.Linq;
using HossamFullAuth .Services.Unit;
using HossamFullAuth .ViewModels.Unit;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;

namespace HossamFullAuth .Controllers.Unit
{
    [Authorize]
    public class UnitController : Controller
    {
        private readonly IUnitManagerService _unitManagerService;

        public UnitController()
        {
            _unitManagerService = new UnitManagerService();
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {

            return View();
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create()
        {

            var projects = _unitManagerService.GetAllProjects();
            if (projects.Count > 0)
            {
                ViewBag.projects = new SelectList(projects, "Id", "Name");
                return View();
            }

            return RedirectToRoute(new {controller = "Project", action = "Create"});

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateUnitViewModel unit)
        {
            if (ModelState.IsValid)
            {
                unit.State = Models.Enums.UnitState.Vacant;
                _unitManagerService.CreateNew(unit);
                return RedirectToAction("Index");
            }

            ViewBag.projects = new SelectList(_unitManagerService.GetAllProjects(), "Id", "Name");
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
                _unitManagerService.Edit(unit);
                return RedirectToAction("Index");
            }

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

            _unitManagerService.Delete(id);
            return RedirectToAction("Index");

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

            return null;
        }
        [HttpGet]
        public ActionResult GetProjectDetails()
        {
            var owners = _unitManagerService.GetAllOwners();
            ViewBag.owners = new SelectList(owners, "Id", "Name");
            ViewBag.projects = new SelectList(_unitManagerService.GetAllProjects(), "Id", "Name");
            ViewBag.bankAccounts= new SelectList(_unitManagerService.GetBankAccountsByOwnersId(owners.FirstOrDefault().Id),
                "Id", "AccountName");
            return PartialView("_ProjectDetailsPartialView");
        }

        [HttpGet]
        public ActionResult GetUnitDetails()
        {

            ViewBag.projects = new SelectList(_unitManagerService.GetAllProjects(), "Id", "Name");
            return PartialView("_UnitDetailsPartialView");
        }

        #endregion
    }
}