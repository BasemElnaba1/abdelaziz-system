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
    // Legacy MVC5 UI is incomplete; keep this module outside the active route surface.
    [NonController]
    [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
    public class RequestController : Controller
    {

        private readonly IRequestManagerService _RequestManagerService;
        private readonly ISupplierServiceManagerService _SupplierServicesManager;
        public RequestController(
            IRequestManagerService requestManagerService,
            ISupplierServiceManagerService supplierServicesManager)
        {
            _RequestManagerService = requestManagerService;
            _SupplierServicesManager = supplierServicesManager;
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
            PopulateLookups();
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

            PopulateLookups();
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
            if (request == null) return NotFound();
            var options = _RequestManagerService.GetLookupOptions();
            ViewBag.listProjects = new SelectList(options.Projects, "Id", "Name", request.ProjectId);
            return View(request);
        }

        [HttpPost]
        public ActionResult Edit(ViewRequestViewModel request)
        {
            if (!ModelState.IsValid)
            {
                var options = _RequestManagerService.GetLookupOptions();
                ViewBag.listProjects = new SelectList(options.Projects, "Id", "Name", request.ProjectId);
                return View(request);
            }

            var result = _RequestManagerService.EditRequest(request);
            if (result.NotFound)
            {
                return NotFound();
            }
            if (!result.Succeeded)
            {
                ModelState.AddModelError(string.Empty, result.Error!);
                var options = _RequestManagerService.GetLookupOptions();
                ViewBag.listProjects = new SelectList(options.Projects, "Id", "Name", request.ProjectId);
                return View(request);
            }

            return RedirectToAction("EditExpensesForContractOrRequest", "Expenses", new { id = request.Id, type = "request" });
        }

        [HttpPost]

        public ActionResult Delete(int id)
        {
            if (!_RequestManagerService.RemoveRequest(id))
            {
                return NotFound();
            }

            return RedirectToAction("Index", "Request");
        }

        [HttpGet]
        public ActionResult Details(int id)
        {
            var request = _RequestManagerService.Details(id);
            return request == null ? NotFound() : View(request);
        }

        public ActionResult DetailsPartialView(int id)
        {
            var request = _RequestManagerService.Details(id);
            return request == null ? NotFound() : PartialView("_DetailsPartialView", request);
        }

        public ActionResult CreateRequestInUnitForSupllier(int id)
        {
            ViewBag.supplierId = id;

            PopulateLookups();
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
            PopulateLookups();
            return View();
        }

        [HttpPost]
        public ActionResult RequestReport(CreateRequestReportViewModel model)
        {
            TempData["model"] = model;
            var result = _RequestManagerService.BuildRequestReport(model);
            ViewBag.total = result.Total;
            return PartialView("_RequestReportResult", result.Items);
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

        private void PopulateLookups()
        {
            var options = _RequestManagerService.GetLookupOptions();
            ViewBag.listProjects = new SelectList(options.Projects, "Id", "Name");
            ViewBag.listSuppliers = new SelectList(options.Suppliers, "Id", "Name");
        }
    }
}
