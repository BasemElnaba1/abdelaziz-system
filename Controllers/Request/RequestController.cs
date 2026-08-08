using HossamFullAuth .Services.Core;
using HossamFullAuth .Services.Expenses;
using HossamFullAuth .Services.Project;
using HossamFullAuth .Services.Request;
using HossamFullAuth .Services.Supplier;
using HossamFullAuth .Services.SupplierService;
using HossamFullAuth .ViewModels.Request;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Microsoft.AspNetCore.Mvc; 

namespace HossamFullAuth .Controllers.Request
{
    public class RequestController : Controller
    {

        private readonly IRequestManagerService _RequestManagerService;
        private readonly IExpensesManagerServices _expensesManagerService;
        private readonly IProjectManagerService _ProjectService;
        private readonly ISupplierManagerServices _SupplierService;
        private readonly ISupplierServiceManagerService _SupplierServicesManager;
        public RequestController()
        {
            _RequestManagerService = new RequestManagerService();
            _ProjectService = new ProjectManagerService();
            _SupplierService = new SupplierManagerServices();
            _SupplierServicesManager = new SupplierServiceManagerService();
            _expensesManagerService = new ExpensesManagerServices();
        }
        // GET: Request
        //[Authorize]

        //----------------------NavBar Request Section------------------------------

        [HttpGet]
        public ActionResult Index()
        {
            return View();
        }

        //[HttpGet]
        //public ActionResult GetAll()
        //{
        //    var model = _RequestManagerService.GetAllRequests();
        //    return PartialView("_GetAll", model);
        //}

        [HttpGet]
        public ActionResult _GetAll()
        {
            var model = _RequestManagerService.GetAllRequests();
            return Json(model);
        }


        [HttpGet]
        public ActionResult GenerateRequest()
        {
            var listSuppliers = _SupplierService.GetAllSuppliers();
            ViewBag.listSuppliers = new SelectList(listSuppliers, "Id", "Name");
            return View();
        }

        [HttpGet]
        public ActionResult GetAllByUniqueId(string id)
        {
            var model = _RequestManagerService.GetAllByUniqueId(id);
            return PartialView("_GetAll", model);
        }

        //-----------------------------------------------------
        [HttpGet]
        public ActionResult GetAllForSupplier(int id)
        {
            return PartialView(_RequestManagerService.GetAllRequestForSupplier(id));
        }

        //[HttpGet]
        //public ActionResult CreateRequestForSupplier(int id)
        //{
        //    return View(id);
        //}

        [HttpGet]
        public ActionResult CreateRequestInProjectForSupllier(int id)
        {
            ViewBag.supplierId = id;

            var listProjects = _ProjectService.GetAllProjects();
            ViewBag.listProjects = new SelectList(listProjects, "Id", "Name", 1);
            return PartialView();
        }

        //-------create request for Project or Unit-----------
        [HttpPost]
        public ActionResult GenerateRequest(CreateRequestViewModel request)
        {
            if (ModelState.IsValid)
            {
                var newRequest = _RequestManagerService.CreateRequestForSupplier(request);
                request.Id = newRequest.Id;
                _expensesManagerService.CreateExpensesForRequest(request);

                //---------------------------Send Email----------------------------

                //var req = _RequestManagerService.GetAllByUniqueId(newRequest.UniqueColm).ElementAt(0);
                //string subject; 
                //string body;
                //if (newRequest.Type == "project")
                //{
                //    subject = string.Format($"{req.Project.Name} Complain Id : {req.UniqueColm}");
                //    body = $"{MailService.projectRequestEmail(FileService.ReadFile(Server.MapPath("~/Files/Emails/projectRequestEmail.txt")), req)}";

                //}
                //else
                //{
                //    subject = string.Format($"{req.Unit.Name} {req.Project.Name} Complain Id : {req.UniqueColm}");
                //    body = $"{MailService.UnitRequestEmail(FileService.ReadFile(Server.MapPath("~/Files/Emails/unitRequestEmail.txt")), req)}";
                //}
                //MailService.SendMail(req.Supplier.Email, subject, body);

                //---------------------------Send Email----------------------------

                return RedirectToAction("Index", "Request");
            }
            else
            {
                return View("error");
            }
        }

        [HttpGet]
        public ActionResult Edit(int id)
        {
            var request = _RequestManagerService.Get(id);
            var listProjects = _ProjectService.GetAllProjects();
            ViewBag.listProjects = new SelectList(listProjects, "Id", "Name", request.ProjectId);
            return View(request);
        }

        [HttpPost]
        public ActionResult Edit(ViewRequestViewModel request)
        {
            var temp = Request.Form["Date"].ToString();
            _RequestManagerService.EditRequest(request);
            return RedirectToAction("EditExpensesForContractOrRequest", "Expenses", new { id = request.Id, type = "request" });
        }

        [HttpGet]

        public ActionResult Delete(int id)
        {
            _RequestManagerService.RemoveRequest(id);
            return RedirectToAction("Index", "Request");
        }

        [HttpGet]
        public ActionResult Details(int id)
        {
            return View(_RequestManagerService.Details(id));
        }

        public ActionResult DetailsPartialView(int id)
        {
            return PartialView("_DetailsPartialView", _RequestManagerService.Details(id));
        }

        public ActionResult CreateRequestInUnitForSupllier(int id)
        {
            ViewBag.supplierId = id;

            var listProjects = _ProjectService.GetAllProjects();
            ViewBag.listProjects = new SelectList(listProjects, "Id", "Name");
            return PartialView("_CreateRequestInUnitForSupllier");
        }

        public ActionResult UnitsByProjectId(int id)
        {
            return Json(_RequestManagerService.UnitsByProjectId(id));
        }

        public ActionResult ServicesForSupplier(int id)
        {
            return Json(_SupplierServicesManager.GetServicesForSupplier(id));
        }

        //--------------------------REPORT-----------------------------//
        [HttpGet]
        public ActionResult RequestReport()
        {
            var listProjects = _ProjectService.GetAllProjects();
            var listSuppliers = _SupplierService.GetAllSuppliers();
            ViewBag.listProjects = new SelectList(listProjects, "Id", "Name");
            ViewBag.listSuppliers = new SelectList(listSuppliers, "Id", "Name");
            return View();
        }

        [HttpPost]
        public ActionResult RequestReport(CreateRequestReportViewModel model)
        {
            TempData["model"] = model;
            var list = _RequestManagerService.RequestReport(model);
            ViewBag.total = list.Sum(n => n.Amount);
            return PartialView("_RequestReportResult", list);
        }


        //------------------------- Export To Excel--------------------------------

        /* TODO: ExportToExcel disabled until Excel migration (RequestExcel excluded from build).
        [HttpGet]
        public void ExportToExcel()
        {

            CreateRequestReportViewModel model = TempData["model"] as CreateRequestReportViewModel;
            var list = _RequestManagerService.RequestReport(model);

            RequestExcel expensesExel = new RequestExcel();
            Response.ClearContent();
            Response.BinaryWrite(expensesExel.GenerateExel(list));
            Response.AddHeader("content-disposition", "attachment; filename=RequestReport.xlsx");
            Response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            Response.Flush();
            Response.End();
        }
        */

    }
}