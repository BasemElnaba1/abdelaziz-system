using HossamFullAuth .Services.Owner;
using HossamFullAuth .ViewModels.Owner;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using Microsoft.AspNetCore.WebUtilities;
using System.Text;

namespace HossamFullAuth .Controllers.Owner
{
    [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
    public class OwnerController : Controller
    {
        private readonly IOwnerManagerService _ownerManagerService;

        public OwnerController(IOwnerManagerService ownerManagerService)
        {
            _ownerManagerService = ownerManagerService;
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> Index([FromServices] HossamFullAuth.Services.Pagination.CatalogIndexQuery lists)
        {
            var model = await lists.OwnersAsync(HttpContext.RequestAborted);
            return model == null ? NotFound() : View(model);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create()
        {
            return View(new CreateOwnerViewModel());
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(CreateOwnerViewModel owner)
        {
            if (ModelState.IsValid)
            {
                var result = await _ownerManagerService.CreateNew(owner);
                if (result.Succeeded)
                {
                    StoreActivationLink(result);
                    return RedirectToAction("Index");
                }

                AddOperationErrors(result);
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
                var editOwner = new EditOwnerViewModel
                {
                    Id = owner.Id,
                    Name = owner.Name,
                    OfficeNumber = owner.OfficeNumber,
                    Address = owner.Address,
                    PhoneNumber = owner.PhoneNumber,
                    TrnNo = owner.TrnNo,
                    PortalEmail = owner.PortalEmail,
                    EnablePortalAccess = owner.EnablePortalAccess,
                    ApplicationUserId = owner.ApplicationUserId
                };
                return View(editOwner);
            }

            return NotFound();

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(EditOwnerViewModel owner)
        {
            if (ModelState.IsValid)
            {
                var result = await _ownerManagerService.Edit(owner);
                if (result.Succeeded)
                {
                    StoreActivationLink(result);
                    return RedirectToAction("Index");
                }

                AddOperationErrors(result);
            }

            return View(owner);

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public IActionResult ClearActivationLink()
        {
            TempData.Remove("OwnerActivationLink");
            return NoContent();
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

            return NotFound();

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Delete(int id)
        {
            var owner = _ownerManagerService.Get(id);
            return owner == null ? NotFound() : View(owner);
        }

        [HttpPost]
        [ActionName("Delete")]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteConfirmed(int id)
        {
            if (await _ownerManagerService.Delete(id))
            {
                return RedirectToAction("Index");
            }

            var owner = _ownerManagerService.Get(id);
            if (owner == null)
            {
                return RedirectToAction("Index");
            }

            ModelState.AddModelError(string.Empty,
                "This owner cannot be deleted while properties are assigned.");
            return View("Delete", owner);
        }

        #endregion

        private void AddOperationErrors(OwnerOperationResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(error.Field, error.Message);
            }
        }

        private void StoreActivationLink(OwnerOperationResult result)
        {
            TempData.Remove("OwnerActivationLink");
            if (string.IsNullOrWhiteSpace(result.ActivationUserId)
                || string.IsNullOrWhiteSpace(result.ActivationToken))
            {
                return;
            }

            var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(result.ActivationToken));
            TempData["OwnerActivationLink"] = Url.Action(
                "ActivateOwnerAccount",
                "Account",
                new { userId = result.ActivationUserId, code },
                protocol: Request.Scheme,
                host: Request.Host.Value);
        }
    }
}
