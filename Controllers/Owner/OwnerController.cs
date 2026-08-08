using HossamFullAuth .Services.Owner;
using HossamFullAuth .ViewModels.Owner;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;

namespace HossamFullAuth .Controllers.Owner
{
    [Authorize]
    public class OwnerController : Controller
    {
        private readonly IOwnerManagerService _ownerManagerService;

        public OwnerController()
        {
            _ownerManagerService = new OwnerManagerService();
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            return View(_ownerManagerService.GetAllOwners());

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateOwnerViewModel owner)
        {

            if (ModelState.IsValid)
            {
                _ownerManagerService.CreateNew(owner);
                return RedirectToAction("Index");
            }

            return View(owner);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Edit(int id)
        {
            var owner = _ownerManagerService.Get(id);
            if (owner != null)
            {
                return View(owner);
            }

            return RedirectToAction("Create");

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(EditOwnerViewModel owner)
        {

            if (ModelState.IsValid)
            {
                _ownerManagerService.Edit(owner);
                return RedirectToAction("Index");
            }

            return View(owner);

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Get(int id)
        {
            var owner = _ownerManagerService.Get(id);
            if (owner != null)
            {
                return View(owner);
            }

            return RedirectToAction("Create");

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Delete(int id)
        {
            _ownerManagerService.Delete(id);
            return RedirectToAction("Index");
        }

        #endregion
    }
}