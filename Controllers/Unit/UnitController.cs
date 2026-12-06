using HossamFullAuth .Services.Unit;
using HossamFullAuth .ViewModels.Unit;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Data;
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
        public async Task<ActionResult> Index(
            int? propertyId,
            [FromServices] HossamFullAuth.Services.Pagination.CatalogIndexQuery lists,
            [FromServices] IUnitOccupancySyncService occupancySync)
        {
            await occupancySync.ReleaseExpiredUnitsAsync(HttpContext.RequestAborted);
            var model = await lists.UnitsAsync(propertyId, HttpContext.RequestAborted);
            return model == null ? NotFound() : View(model);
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

            return NotFound();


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
        public async Task<ActionResult> Get(
            int id,
            [FromServices] AppDbContext db,
            [FromServices] IUnitOccupancySyncService occupancySync,
            CancellationToken cancellationToken = default)
        {
            await occupancySync.ReleaseIfExpiredAsync(id, cancellationToken);
            var unit = _unitOfWorkSafeGet(id);
            if (unit == null)
            {
                return NotFound();
            }

            var today = DateTime.Today;
            var contracts = await db.Contracts
                .AsNoTracking()
                .Include(contract => contract.Tenant)
                .Where(contract => !contract.IsDeleted && contract.UnitId == id)
                .OrderBy(contract => contract.StartDate)
                .ThenBy(contract => contract.Id)
                .Select(contract => new
                {
                    contract.Id,
                    contract.InvoiceNo,
                    contract.TawtheeqNo,
                    contract.TenantId,
                    TenantName = contract.Tenant != null
                        ? (contract.Tenant.FirstName + " " + contract.Tenant.LastName).Trim()
                        : string.Empty,
                    contract.StartDate,
                    contract.EndDate,
                    contract.ContractAmount,
                    contract.ContractState
                })
                .ToListAsync(cancellationToken);

            unit.ContractHistory = contracts
                .Select(contract => UnitContractHistoryItemViewModel.Create(
                    contract.Id,
                    contract.InvoiceNo,
                    contract.TawtheeqNo,
                    contract.TenantId,
                    contract.TenantName,
                    contract.StartDate,
                    contract.EndDate,
                    contract.ContractAmount,
                    contract.ContractState,
                    today))
                .ToList();

            return View(unit);
        }

        private ViewUnitViewModel? _unitOfWorkSafeGet(int id) => _unitManagerService.Get(id);

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Delete(int id)
        {
            var unit = _unitManagerService.Get(id);
            if (unit != null)
            {
                return View(unit);
            }

            return NotFound();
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
        public async Task<JsonResult> GetAll(
            [FromServices] HossamFullAuth.Services.Pagination.CatalogIndexQuery lists,
            [FromServices] HossamFullAuth.Services.Pagination.ListPagination pagination,
            CancellationToken cancellationToken)
        {
            var result = await lists.UnitsAsync(null, cancellationToken);
            return Json(new { Items = result?.Units, pagination.Model!.CurrentPage,
                pagination.Model.PageSize, pagination.Model.TotalRecords, pagination.Model.TotalPages });
        }
        #endregion

        #region Return PartialView

        [NonAction]
        [HttpGet]
        public ActionResult UnitHistory(int id)
        {
            if (id != 0)
            {

                return PartialView("UnitHistory", _unitManagerService.GetUnitHistory(id));
            }

            return NotFound();
        }
        [NonAction]
        [HttpGet]
        public ActionResult GetProjectDetails()
        {
            var options = _unitManagerService.BuildProjectDetailsOptions();
            ViewBag.owners = new SelectList(options.Owners, "Id", "Name");
            ViewBag.projects = new SelectList(options.Projects, "Id", "Name");
            ViewBag.bankAccounts = new SelectList(options.BankAccounts, "Id", "AccountName");
            return PartialView("_ProjectDetailsPartialView");
        }

        [NonAction]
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
