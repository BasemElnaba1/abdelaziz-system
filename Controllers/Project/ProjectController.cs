using System.Linq;
using HossamFullAuth .Services.Project;
using HossamFullAuth .ViewModels.Project;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;

namespace HossamFullAuth .Controllers.Project
{
    [Authorize]
    public class ProjectController : Controller
    {
        private readonly IProjectManagerService _projectManagerService;

        public ProjectController()
        {
            _projectManagerService = new ProjectManagerService();
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            return View(_projectManagerService.GetAllProjects());
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create()
        {

            if (_projectManagerService.GetAllOwners().Count > 0)
            {
                var owners = _projectManagerService.GetAllOwners();
                ViewBag.owners = new SelectList(owners, "Id", "Name");
                ViewBag.bankAccounts = new SelectList(_projectManagerService.GetBankAccountsByOwnersId(owners.FirstOrDefault().Id),
                    "Id", "AccountName");
                return View();
            }

            return RedirectToRoute(new {controller = "Owner", action = "Create"});
        }


        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateProjectViewModel project)
        {

            if (ModelState.IsValid)
            {
                _projectManagerService.CreateNew(project);
                return RedirectToAction("Index");
            }
            var owners = _projectManagerService.GetAllOwners();
            ViewBag.owners = new SelectList(owners, "Id", "Name");
            ViewBag.bankAccounts = new SelectList(_projectManagerService.GetBankAccountsByOwnersId(owners.FirstOrDefault().Id),
                "Id", "AccountName");
            return View(project);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Edit(int id)
        {
            var project = _projectManagerService.Get(id);
            if (project != null)
            {
                var owners = _projectManagerService.GetAllOwners();
                ViewBag.owners = new SelectList(owners, "Id", "Name");
                ViewBag.bankAccounts = new SelectList(_projectManagerService.GetBankAccountsByOwnersId(project.OwnerId),
                    "Id", "AccountName");
                return View(project);
            }

            return RedirectToAction("Create");
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(EditProjectViewModel project)
        {

            if (ModelState.IsValid)
            {
                _projectManagerService.Edit(project);
                return RedirectToAction("Index");
            }

            var owners = _projectManagerService.GetAllOwners();
            ViewBag.owners = new SelectList(owners, "Id", "Name");
            ViewBag.bankAccounts = new SelectList(_projectManagerService.GetBankAccountsByOwnersId(owners.FirstOrDefault().Id),
                "Id", "AccountName");
            return View(project);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Get(int id)
        {
            var project = _projectManagerService.Get(id);
            if (project != null)
            {
                return View(project);
            }

            return RedirectToAction("Create");

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Delete(int id)
        {
            _projectManagerService.Delete(id);
            return RedirectToAction("Index");

        }

        #endregion

        #region Return Json
        [HttpGet]
        public JsonResult GetAllProject()
        {
            return Json(_projectManagerService.GetAllProjects());
        }
        #endregion

        #region Return PartialView

        public ActionResult GetAccounts(int id)
        {
            return PartialView("Accounts", _projectManagerService.GetBankAccountsByOwnersId(id));
        }

        #endregion
    }
}