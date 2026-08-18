using HossamFullAuth .Services.SupplierContract;
using HossamFullAuth .ViewModels.SupplierContractViewModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth .Controllers.SupplierContract
{
    public class SupplierContractController : Controller
    {
        private readonly ISupplierContractManagerService _SupplierContractService;

        public SupplierContractController(ISupplierContractManagerService supplierContractService)
        {
            _SupplierContractService = supplierContractService;
        }
        [HttpGet]
        public ActionResult GetAllForSupplier(int id)
        {

            return PartialView(_SupplierContractService.GetAllContractForSupplier(id));
        }
        [HttpGet]
        public ActionResult CreateContractForSupplier(int id)
        {
            ViewBag.supplierId = id;
            ViewBag.listProjects = new SelectList(_SupplierContractService.GetProjectOptions(), "Id", "Name", 1);
            return View(new CreateSupplierContractViewModel { SupplierId = id });
        }

        [HttpPost]
        public ActionResult CreateContractForSupplier(CreateSupplierContractViewModel supplierContract)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.supplierId = supplierContract.SupplierId;
                ViewBag.listProjects = new SelectList(
                    _SupplierContractService.GetProjectOptions(),
                    "Id",
                    "Name",
                    supplierContract.ProjectId);
                return View(supplierContract);
            }

            var newSupplierContract = _SupplierContractService.CreateContractForSupplier(supplierContract, Server.MapPath("~/Attachments/SupplierContract"));
            return RedirectToAction("EditExpensesForContractOrRequest", "Expenses", new { id = newSupplierContract.Id, type = "contract" });
        }

        [HttpGet]
        public ActionResult Details(int id)
        {
            var contract = _SupplierContractService.Details(id);
            return contract == null ? NotFound() : View(contract);
        }

        public ActionResult DetailsPartialView(int id)
        {
            var contract = _SupplierContractService.Details(id);
            return contract == null ? NotFound() : PartialView("_DetailsPartialView", contract);
        }

        [HttpGet]
        public ActionResult Edit(int id)
        {
            var supplierContract = _SupplierContractService.Get(id);
            if (supplierContract == null)
            {
                return NotFound();
            }

            ViewBag.listProjects = new SelectList(
                _SupplierContractService.GetProjectOptions(),
                "Id",
                "Name",
                supplierContract.ProjectId);
            return View(supplierContract);
        }

        [HttpPost]
        public ActionResult Edit(ViewSupplierContractViewModel supplierContract)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.listProjects = new SelectList(
                    _SupplierContractService.GetProjectOptions(),
                    "Id",
                    "Name",
                    supplierContract.ProjectId);
                return View(supplierContract);
            }

            if (!_SupplierContractService.EditSupplierContract(supplierContract, Server.MapPath("~/Attachments/SupplierContract")))
            {
                return NotFound();
            }

            return RedirectToAction("EditExpensesForContractOrRequest", "Expenses", new { id = supplierContract.SupplierContractId, type = "contract" });
            //return RedirectToAction("Edit", new { supplierContract.SupplierContractId });
        }

        [HttpGet]
        public ActionResult Delete(int? contractid, int supplierId)
        {
            if (!_SupplierContractService.RemoveSupplierContract(contractid))
            {
                return NotFound();
            }

            return RedirectToAction("Details", "Supplier", new { id = supplierId });
        }

        [HttpGet]
        public ActionResult CloseContract(int? id)
        {
            if (!_SupplierContractService.CloseContract(id))
            {
                return NotFound();
            }

            return RedirectToAction(actionName: "Index", controllerName: "Home");
        }

        [HttpGet]
        public ActionResult Renew(int? supplierContractId , int SupplierId)
        {
            if (!_SupplierContractService.CloseContract(supplierContractId))
            {
                return NotFound();
            }

            return RedirectToAction("CreateContractForSupplier",new { id = SupplierId });
        }
    }
}
