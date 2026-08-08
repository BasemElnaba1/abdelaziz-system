using HossamFullAuth .Services.Project;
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
        private readonly IProjectManagerService _ProjectService;

        public SupplierContractController()
        {
            _ProjectService = new ProjectManagerService();
            _SupplierContractService = new SupplierContractManagerService();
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
            var listProjects = _ProjectService.GetAllProjects();
            ViewBag.listProjects = new SelectList(listProjects, "Id", "Name", 1);
            return View();
        }

        [HttpPost]
        public ActionResult CreateContractForSupplier(CreateSupplierContractViewModel supplierContract)
        {
            var newSupplierContract = _SupplierContractService.CreateContractForSupplier(supplierContract, Server.MapPath("~/Attachments/SupplierContract"));
            return RedirectToAction("EditExpensesForContractOrRequest", "Expenses", new { id = newSupplierContract.Id, type = "contract" });
        }

        [HttpGet]
        public ActionResult Details(int id)
        {
            return View(_SupplierContractService.Details(id));
        }

        public ActionResult DetailsPartialView(int id)
        {
            return PartialView("_DetailsPartialView", _SupplierContractService.Details(id));
        }

        [HttpGet]
        public ActionResult Edit(int id)
        {
            var supplierContract = _SupplierContractService.Get(id);
            var listProjects = _ProjectService.GetAllProjects();
            ViewBag.listProjects = new SelectList(listProjects, "Id", "Name", supplierContract.ProjectId);
            return View(supplierContract);
        }

        [HttpPost]
        public ActionResult Edit(ViewSupplierContractViewModel supplierContract)
        {
            _SupplierContractService.EditSupplierContract(supplierContract, Server.MapPath("~/Attachments/SupplierContract"));
            return RedirectToAction("EditExpensesForContractOrRequest", "Expenses", new { id = supplierContract.SupplierContractId, type = "contract" });
            //return RedirectToAction("Edit", new { supplierContract.SupplierContractId });
        }

        [HttpGet]
        public ActionResult Delete(int? contractid, int supplierId)
        {
            _SupplierContractService.RemoveSupplierContract(contractid);
            return RedirectToAction("Details", "Supplier", new { id = supplierId });
        }

        [HttpGet]
        public ActionResult CloseContract(int? id)
        {
            _SupplierContractService.CloseContract(id);
            return RedirectToAction(actionName: "Index", controllerName: "Home");
        }

        [HttpGet]
        public ActionResult Renew(int? supplierContractId , int SupplierId)
        {
            _SupplierContractService.CloseContract(supplierContractId);
            return RedirectToAction("CreateContractForSupplier",new { id = SupplierId });
        }
    }
}