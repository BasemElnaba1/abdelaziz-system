
using HossamFullAuth .Services.Accounts;
using HossamFullAuth .Services.Expenses;
using HossamFullAuth .Services.Project;
using HossamFullAuth .Services.Request;
using HossamFullAuth .Services.Supplier;
using HossamFullAuth .Services.SupplierContract;
using HossamFullAuth .ViewModels.Expenses;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth .Controllers.Expenses
{
    public class ExpensesController : Controller
    {
        private readonly IExpensesManagerServices _ExpensesServices;
        private readonly IRequestManagerService _RequestServices;

        public ExpensesController(
            IExpensesManagerServices expensesServices,
            IRequestManagerService requestServices)
        {
            _ExpensesServices = expensesServices;
            _RequestServices = requestServices;
        }

        //public ActionResult ClearExpenses(int id)
        //{
        //    _ExpensesServices.ClearExpenses(id);
        //    return RedirectToAction(actionName: "Index", controllerName:"Home");
        //}

        //---------------------- start edit no of payment and expenses ----------------

        //--- big view-----//
        [HttpGet]
        public ActionResult EditExpensesForContractOrRequest(int? id, string type)
        {
            return View(_ExpensesServices.GetEditViewModel(id, type));
        }

        //--- forms of all expenses----//

        [HttpGet]
        public ActionResult GetExpensesForContractOrRequest(int? id, string type)
        {
            var model = _ExpensesServices.GetExpenseLines(id, type);
            ViewBag.listAccounts = new SelectList(model.Accounts, "Id", "AccountName", 1);
            return PartialView(model.Expenses);

        }

        [HttpGet]
        public ActionResult EditNoOfPayment(int? id, string type, int noOfPayment)
        {
            return _ExpensesServices.ChangePaymentCount(id, type, noOfPayment)
                ? RedirectToAction("EditExpensesForContractOrRequest", new { id, type })
                : View("error");

        }

        [HttpPost]
        public ActionResult EditExpenses(ViewExpensesViewModel expenses)
        {

            _ExpensesServices.EditExpenses(expenses , Server.MapPath("~/Attachments/Expenses"));


            int? id;
            if (expenses.SupplierContractId != null)
            {
                id = expenses.SupplierContractId;
                return RedirectToAction("EditExpensesForContractOrRequest", new { id = id, type = "contract" });
            }
            else
            {
                id = expenses.RequestId;
                if (!id.HasValue)
                {
                    return BadRequest();
                }

                _RequestServices.CheckState(id.Value);
                return RedirectToAction("EditExpensesForContractOrRequest", new { id = id, type = "request" });

            }
        }

        //-------------------- end edit no of payment and expenses ----------------


        public ActionResult Details(int id)
        {
            return PartialView("_ExpensesDetails", _ExpensesServices.get(id));
        }

        //------------------- Expenses Export To Exel------------------------------------------
        [HttpGet]
        public ActionResult ExpensesReport()
        {
            PopulateReportLookups();
            return View();
        }

        [HttpPost]
        public ActionResult ExpensesReport(CreateExpensesReportViewModel model)
        {

            TempData["model"] = model; // for Export to Exel
            var result = _ExpensesServices.BuildExpensesReport(model);
            ViewBag.total = result.Total;
            ViewBag.type = result.IsUnitReport ? "unit" : "project";
            ViewBag.unitShareFromProjectExp = result.UnitShareFromProjectExpenses;
            ViewBag.costsIncliudeProject = result.TotalIncludingProjectExpenses;
            return PartialView("_ExpensesReport", result.Items);
        }


        /* TODO: Export disabled until Excel migration (ExpensesExel excluded from build).
        [HttpGet]
        public void Export()
        {

            CreateExpensesReportViewModel model = TempData["model"] as CreateExpensesReportViewModel;
            var list = _ExpensesServices.ChangeToExpensesExelViewMOdel(_ExpensesServices.RBySupplier(model));

            ExpensesExel expensesExel = new ExpensesExel();
            Response.ClearContent();
            Response.BinaryWrite(expensesExel.GenerateExel(list));
            Response.AddHeader("content-disposition","attachment; filename=ExpensesReport.xlsx");
            Response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            Response.Flush();
            Response.End();
        }
        */

        //---------------Project Expenses Report---------------------------------------------
        [HttpGet]
        public ActionResult ProjectExpensesReport()
        {
            PopulateReportLookups();
            return View();
        }

        [HttpPost]
        public ActionResult ProjectExpensesReport(CreateProjectExpensesReportViewModel model)
        {
            TempData["model"] = model; // for Export to Exel
            var list = _ExpensesServices.ProjectExpensesReport(model);
            return PartialView("_ProjectExpensesReport",list);
        }

        /* TODO: ProjectExpensesExport disabled until Excel migration (ProjectExpensesExel excluded from build).
        [HttpGet]
        public void ProjectExpensesExport()
        {

            CreateProjectExpensesReportViewModel model = TempData["model"] as CreateProjectExpensesReportViewModel;
            var list = _ExpensesServices.ProjectExpensesReport(model);

            ProjectExpensesExel projectExpensesExel = new ProjectExpensesExel();
            Response.ClearContent();
            Response.BinaryWrite(projectExpensesExel.GenerateExel(list,model.ProjectName));
            Response.AddHeader("content-disposition", "attachment; filename=ProjectExpensesReport.xlsx");
            Response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            Response.Flush();
            Response.End();
        }
        */



        //---------------Supplier Expenses Report---------------------------------------------
        [HttpGet]
        public ActionResult SupplierExpensesReport()
        {
            PopulateReportLookups();
            return View();
        }

        [HttpPost]
        public ActionResult _GetAll(CreateSupplierExpensesReportViewModel model)
        {
            var list = _ExpensesServices.SupplierExpensesReport(model);
            return Json(list);
        }

        [HttpPost]
        public ActionResult SupplierExpensesReport(CreateSupplierExpensesReportViewModel model)
        {
            //TempData["model"] = model; // for Export to Exel
            //var list = _ExpensesServices.SupplierExpensesReport(model);
            return PartialView("_SupplierExpensesReport");
        }

        /* TODO: SupplierExpensesExport disabled until Excel migration (SupplierExpensesExel excluded from build).
        [HttpGet]
        public void SupplierExpensesExport()
        {

            CreateSupplierExpensesReportViewModel model = TempData["model"] as CreateSupplierExpensesReportViewModel;
            var list = _ExpensesServices.SupplierExpensesReport(model);

            SupplierExpensesExel supplierExpensesExel = new SupplierExpensesExel();
            Response.ClearContent();
            Response.BinaryWrite(supplierExpensesExel.GenerateExel(list, model.SupplierName));
            Response.AddHeader("content-disposition", "attachment; filename=SupplierExpensesReport.xlsx");
            Response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            Response.Flush();
            Response.End();
        }
        */



        //----------------Depit Expenses Report----------------------------------------------
        [HttpGet]
        public ActionResult DebitsReport()
        {
            PopulateReportLookups();
            return View();
        }

        [HttpPost]
        public ActionResult DebitsReport(CreateDebitsReportViewModel model)
        {
            TempData["model"] = model; // for Export to Exel
            var result = _ExpensesServices.BuildDebitsReport(model);
            ViewBag.total = result.Total;
            return PartialView("_DebitsReport", result.Items);
        }

        /* TODO: DebitsReportExport disabled until Excel migration (DebitsExpensesExcel excluded from build).
        [HttpGet]
        public void DebitsReportExport()
        {

            CreateDebitsReportViewModel model = TempData["model"] as CreateDebitsReportViewModel;
            var list = _ExpensesServices.DebitsReport(model);

            DebitsExpensesExcel debitsExel = new DebitsExpensesExcel();
            Response.ClearContent();
            Response.BinaryWrite(debitsExel.GenerateExel(list));
            Response.AddHeader("content-disposition", "attachment; filename=DebitsReport.xlsx");
            Response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            Response.Flush();
            Response.End();
        }
        */


        //-----------UN clear Expenses-------------------------------------------------------
        [HttpGet]
        public  ActionResult UnClearExpenses(int id)
        {

            var expenses = _ExpensesServices.UnClearExpenses(id);

            int? typeid;
            if (expenses.SupplierContract != null)
            {
                typeid = expenses.SupplierContract.SupplierContractId;
                return RedirectToAction(actionName: "GetExpensesForContractOrRequest", controllerName: "Expenses", routeValues: new { id = typeid, type = "contract" });
            }
            else
            {
                typeid = expenses.Request.Id;
                _RequestServices.CheckState((int)typeid);
                return RedirectToAction(actionName: "GetExpensesForContractOrRequest", controllerName: "Expenses", routeValues: new { id = typeid, type = "request" });

            }
        }

        private void PopulateReportLookups()
        {
            var options = _ExpensesServices.GetReportLookupOptions();
            ViewBag.listAccounts = new SelectList(options.Accounts, "Id", "AccountName");
            ViewBag.listProjects = new SelectList(options.Projects, "Id", "Name");
            ViewBag.listSuppliers = new SelectList(options.Suppliers, "Id", "Name");
        }
    }
}
