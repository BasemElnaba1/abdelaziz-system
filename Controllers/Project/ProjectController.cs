using HossamFullAuth .Services.Project;
using HossamFullAuth .ViewModels.Project;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth.Security;

namespace HossamFullAuth .Controllers.Project
{
    [Authorize(Roles = RoleName.All)]
    public class ProjectController : Controller
    {
        private readonly IProjectManagerService _projectManagerService;

        public ProjectController(IProjectManagerService projectManagerService)
        {
            _projectManagerService = projectManagerService;
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            return View(_projectManagerService.BuildIndexViewModel());
        }

        #region Actions

        [HttpGet]
        [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
        public ActionResult Create()
        {
            return View(_projectManagerService.BuildCreateViewModel());
        }


        [HttpPost]
        [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateProjectViewModel project)
        {
            if (ModelState.IsValid)
            {
                var result = _projectManagerService.CreateNew(project);
                if (result.Succeeded)
                {
                    return RedirectToAction("Index");
                }
                AddOperationErrors(result);
            }

            _projectManagerService.PrepareCreateViewModel(project);
            return View(project);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Edit(int id)
        {
            var project = _projectManagerService.GetForEdit(id);
            if (project != null)
            {
                _projectManagerService.PrepareEditViewModel(project);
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
                var result = _projectManagerService.Edit(project);
                if (result.Succeeded)
                {
                    return RedirectToAction("Index");
                }
                AddOperationErrors(result);
            }

            _projectManagerService.PrepareEditViewModel(project);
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
            var project = _projectManagerService.Get(id);
            if (project != null)
            {
                return View(project);
            }

            return RedirectToAction("Index");
        }

        [HttpPost]
        [ActionName("Delete")]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteConfirmed(int id)
        {
            if (_projectManagerService.Delete(id))
            {
                return RedirectToAction("Index");
            }

            var project = _projectManagerService.Get(id);
            if (project == null)
            {
                return RedirectToAction("Index");
            }

            ModelState.AddModelError(string.Empty,
                "This property cannot be deleted while it has linked units or other records.");
            return View("Delete", project);

        }

        #endregion

        private void AddOperationErrors(ProjectOperationResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(error.Field, error.Message);
            }
        }

        #region Return Json
        [HttpGet]
        public JsonResult GetAllProject()
        {
            return Json(_projectManagerService.GetAllProjects());
        }
        #endregion

        #region Return PartialView

        public ActionResult GetAccounts(int? id)
        {
            return PartialView("Accounts", id.HasValue
                ? _projectManagerService.GetBankAccountsByOwnersId(id.Value)
                : []);
        }

        #endregion
    }
}
