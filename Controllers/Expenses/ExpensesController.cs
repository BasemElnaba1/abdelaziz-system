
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
        private readonly ISupplierContractManagerService _SupplierContractServices;
        private readonly IRequestManagerService _RequestServices;
        private readonly IProjectManagerService _ProjectService;
        private readonly ISupplierManagerServices _SupplierService;
        private readonly IBankAccountServiceManager _BankAccountManagerService;

        public ExpensesController()
        {
            _ExpensesServices = new ExpensesManagerServices();
            _SupplierContractServices = new SupplierContractManagerService();
            _RequestServices = new RequestManagerService();
            _ProjectService = new ProjectManagerService();
            _SupplierService = new SupplierManagerServices();
            _BankAccountManagerService = new BankAccountServiceManager();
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
            if (type == "contract")
            {
                var accounts = _BankAccountManagerService.GetAllAccounts();
                ViewBag.listAccounts = new SelectList(accounts, "Id", "AccountName", 1);
                var expenses = _ExpensesServices.GetExpensesForContract(id);
                return PartialView(expenses);
            }
            else
            {
                var accounts = _BankAccountManagerService.GetAllAccounts();
                ViewBag.listAccounts = new SelectList(accounts, "Id", "AccountName", 1);
                var expenses = _ExpensesServices.GetExpensesForRequest(id);
                return PartialView(expenses);
            }

        }

        [HttpGet]
        public ActionResult EditNoOfPayment(int? id, string type, int noOfPayment)
        {
            if (type == "contract")
            {
                _ExpensesServices.DeleteAllExpensesForContract(id);
                _SupplierContractServices.EditNoOfPayment(id, noOfPayment);
                _ExpensesServices.CreateExpensesForContract(id);
                return RedirectToAction("EditExpensesForContractOrRequest", new { id = id, type = "contract" });
            }
            else if (type == "request")
            {
                _ExpensesServices.DeleteAllExpensesForRequest(id);
                _RequestServices.EditNoOfPayment(id, noOfPayment);
                _ExpensesServices.CreateExpensesForRequest(id);
                return RedirectToAction("EditExpensesForContractOrRequest", new { id = id, type = "request" });
            }
            else
            {
                return View("error");
            }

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
                _RequestServices.CheckState((int)id);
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
            var listSuppliers = _SupplierService.GetAllSuppliers();
            var listProjects = _ProjectService.GetAllProjects();
            var accounts = _BankAccountManagerService.GetAllAccounts();

            ViewBag.listAccounts = new SelectList(accounts, "Id", "AccountName");
            ViewBag.listProjects = new SelectList(listProjects, "Id", "Name");
            ViewBag.listSuppliers = new SelectList(listSuppliers, "Id", "Name");
            return View();
        }

        [HttpPost]
        public ActionResult ExpensesReport(CreateExpensesReportViewModel model)
        {

            TempData["model"] = model; // for Export to Exel
            var list = _ExpensesServices.RBySupplier(model);
            var costs = list.Sum(n => n.Amount);
            
            ViewBag.total = costs;
            ViewBag.type = "project";

            if (model.UnitId != 0)
            {
                ViewBag.type = "unit";
                var unitShareFromProjectExp = _ExpensesServices.UnitShareFromProjectExp(model);
                ViewBag.unitShareFromProjectExp = unitShareFromProjectExp;
                ViewBag.costsIncliudeProject = unitShareFromProjectExp + costs;
            }
            return PartialView("_ExpensesReport", list);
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
            var listProjects = _ProjectService.GetAllProjects();
            ViewBag.listProjects = new SelectList(listProjects, "Id", "Name");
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
            var listSuppliers = _SupplierService.GetAllSuppliers();
            ViewBag.listSuppliers = new SelectList(listSuppliers, "Id", "Name");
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
            var listProjects = _ProjectService.GetAllProjects();
            var listAccounts = _BankAccountManagerService.GetAllAccounts();

            ViewBag.listAccounts = new SelectList(listAccounts, "Id", "AccountName");
            ViewBag.listProjects = new SelectList(listProjects, "Id", "Name");
            return View();
        }

        [HttpPost]
        public ActionResult DebitsReport(CreateDebitsReportViewModel model)
        {
            TempData["model"] = model; // for Export to Exel
            var list = _ExpensesServices.DebitsReport(model);
            var total = list.Sum(n => n.Ammount);
            ViewBag.total = total;
            return PartialView("_DebitsReport",list);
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
    }
}