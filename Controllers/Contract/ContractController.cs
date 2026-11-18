using HossamFullAuth .Models;
using HossamFullAuth .Services.Contract;
using HossamFullAuth .ViewModels.CloseContract;
using HossamFullAuth .ViewModels.Contract;
using HossamFullAuth .ViewModels.Payment;
using HossamFullAuth .ViewModels.Termination;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models.Enums;
using HossamFullAuth .Services.Core;
using HossamFullAuth .Services.MultiUnit;
using HossamFullAuth .ViewModels.Cash;
using HossamFullAuth .ViewModels.Cheque;
using HossamFullAuth .ViewModels.ChequeWithOutDate;
using HossamFullAuth .ViewModels.Deposit;
using HossamFullAuth .ViewModels.Project;
using HossamFullAuth .ViewModels.Transfer;
using HossamFullAuth .Services.EmailHistory;
using HossamFullAuth .ViewModels.CaseContract;
//using CrystalDecisions.CrystalReports.Engine;
using Type = HossamFullAuth .Models.Enums.Type;

namespace HossamFullAuth .Controllers.Contract
{
    [Authorize(Roles = RoleName.All)]
    public class ContractController : Controller
    {
        public static IEnumerable<CustomizeViewContractViewModel>? Cache { get; set; }
        private readonly IContractManagerService _contractManagerService;
        private readonly IMultiUnitManagerService _unitManagerService;
        private readonly IEmailHistoryManagerService _emailHistoryManagerService;

        public ContractController(
            IContractManagerService contractManagerService,
            IMultiUnitManagerService unitManagerService,
            IEmailHistoryManagerService emailHistoryManagerService)
        {
            _contractManagerService = contractManagerService;
            _unitManagerService = unitManagerService;
            _emailHistoryManagerService = emailHistoryManagerService;
        }

        [HttpGet]
        [Authorize(Policy = HossamFullAuth.Security.AuthorizationPolicies.AdministratorsAndEmployees)]
        public async Task<IActionResult> ExportExcel([FromServices] HossamFullAuth.Services.Pagination.CatalogIndexQuery lists)
        {
            var page = await lists.ContractsAsync(HttpContext.RequestAborted, paginate: false);
            return File(HossamFullAuth.Services.Export.ListExcelExport.Contracts(page.Contracts),
                HossamFullAuth.Services.Export.ListExcelExport.ContentType, "Contracts.xlsx");
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> Index([FromServices] HossamFullAuth.Services.Pagination.CatalogIndexQuery lists)
        {
            var model = await lists.ContractsAsync(HttpContext.RequestAborted);
            return model == null ? NotFound() : View(model);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Create()
        {
            var preparation = _contractManagerService.PrepareCreate(DateTime.Now);
            if (preparation.Model != null)
            {
                return View(preparation.Model);
            }

            return RedirectToRoute(new
            {
                controller = preparation.MissingController ?? "Unit",
                action = "Create"
            });
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult Create(CreateContractViewModel contract)
        {
            if (ModelState.IsValid)
            {
                var result = _contractManagerService.CreateContract(
                    contract,
                    ReadPaymentSchedule());
                if (result.Succeeded)
                {
                    return RedirectToAction("Get", new { id = result.ContractId });
                }

                AddOperationErrors(result);
            }

            _contractManagerService.PrepareCreateViewModel(contract);
            return View(contract);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Get(int id)
        {

            var contract = _contractManagerService.Get(id);
            if (contract != null)
            {
                return View(contract);
            }
            return NotFound();

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Edit(int id)
        {

            var temp = _contractManagerService.BuildEditViewModel(id);
            if (temp != null)
            {
                return View(temp);
            }
            return NotFound();

        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(
            EditContractViewModel contract,
            CancellationToken cancellationToken)
        {
            if (ModelState.IsValid)
            {
                var result = await _contractManagerService.UpdateContractAsync(
                    contract,
                    ReadPaymentSchedule(),
                    cancellationToken);
                if (result.Succeeded)
                {
                    return RedirectToAction("Get", new { id = result.ContractId });
                }

                AddOperationErrors(result);
            }

            _contractManagerService.PrepareEditViewModel(contract);
            return View(contract);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AddNote(int id, string? newNote)
        {
            var result = _contractManagerService.AddNote(id, newNote);
            if (result.Succeeded)
            {
                TempData["ContractNoteSuccess"] = "Note added.";
                return RedirectToAction("Get", new { id });
            }

            var contract = _contractManagerService.Get(id);
            if (contract == null) return NotFound();
            ViewData["NewNote"] = newNote;
            ViewData["ContractNoteError"] = string.Join(" ", result.Errors.Select(error => error.Message));
            return View("Get", contract);
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult EditNotes(EditContractNotesViewModel model)
        {
            if (model.Id != 0)
            {
                _contractManagerService.EditNotes(model);
                return RedirectToAction("Get",
                    new
                    {
                        id = model.Id
                    });

            }

            return RedirectToAction("Index");
        }

        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult ChangeDeposit(int id)
        {

            var temp = _contractManagerService.Get(id);
            if (temp != null)
            {
                return View(temp);
            }
            else
            {
                return RedirectToAction("Create");
            }

        }

        [NonAction]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]
        public ActionResult ChangeDeposit(EditContractViewModel editContract)
        {

            if (ModelState.IsValid)
            {
                _contractManagerService.EditDeposit(editContract, Server.MapPath("~/Attachments/Contract"));
                return RedirectToAction("Index");
            }

            return View(editContract);

        }

        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult MailHistory(int? id)
        {
            if (id != null && id != 0)
            {
                ViewBag.contractId = id;
                return View(_emailHistoryManagerService.GetListByContractId((int) id));
            }

            return RedirectToAction("Index");
        }

        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult MailBody(int? id)
        {
            if (id != null && id != 0)
            {
                ViewBag.contractId = id;
                return View(_emailHistoryManagerService.Get((int) id));
            }

            return RedirectToAction("Index");
        }

        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult ContractMultiUnit(int id)
        {
            var list = _unitManagerService.GetAllUnitsByContractId(id);
            ViewBag.contractId = id;
            return View(list);
        }

        #region ReNew Contract

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult NewContract(int id)
        {
            var contract = _contractManagerService.BuildRenewalViewModel(id, DateTime.Now);
            return contract == null
                ? NotFound()
                : View(contract);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> NewContract(CreateContractViewModel contract)
        {
            if (ModelState.IsValid)
            {
                var result = await _contractManagerService.RenewContractAsync(
                    contract,
                    ReadPaymentSchedule());
                if (result.Succeeded)
                {
                    return RedirectToAction("Get", new { id = result.ContractId });
                }

                AddOperationErrors(result);
            }

            _contractManagerService.PrepareRenewalViewModel(contract);
            return View("NewContract", contract);
        }


        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult RenewContract()
        {
            PopulateLookupOptions(ContractLookupMode.Renewal);
            return View();

        }

        #endregion

        #region Close Contract

        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult CloseContract()
        {
            PopulateLookupOptions(ContractLookupMode.Occupied);
            return View();

        }

        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> CloseContractConfirm(int id, CancellationToken cancellationToken)
        {

            var model = await _contractManagerService.BuildCloseContractViewModelAsync(
                id,
                DateTime.Now,
                cancellationToken);
            return model == null ? RedirectToAction("CloseContract") : View(model);

        }

        [NonAction]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> CloseContractConfirm(
            CreateCloseContractViewModel closeContract,
            CancellationToken cancellationToken)
        {

            if (ModelState.IsValid)
            {
                var result = await _contractManagerService.CloseContractAsync(
                    closeContract,
                    Server.MapPath("~/Attachments/Contract"),
                    cancellationToken);
                if (result.Succeeded)
                {
                    return RedirectToAction("Index");
                }

                AddOperationErrors(result);
            }

            return View(closeContract);

        }

        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> Close(int id, CancellationToken cancellationToken)
        {

            var temp = await _contractManagerService.GetClosableContractAsync(id, cancellationToken);
            if (temp != null)
            {
                return View(temp);
            }

            return RedirectToAction("CloseContract");
        }


        [NonAction]
        public ActionResult GetClose(int id)
        {
            var close = _contractManagerService.GetClose(id);
            if (close == null)
            {
                return RedirectToAction("Index");
            }

            return View(close);
        }

        #endregion


        #region Case Contract

        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult CaseContract()
        {
            PopulateLookupOptions(ContractLookupMode.Occupied);
            return View();

        }

        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult CaseContractConfirm(int id)
        {

            var model = _contractManagerService.BuildCaseContractViewModel(id, DateTime.Now);
            return model == null ? RedirectToAction("CaseContract") : View(model);

        }

        [NonAction]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]
        public ActionResult CaseContractConfirm(CreateCaseContractViewModel model)
        {

            if (ModelState.IsValid)
            {
                var result = _contractManagerService.CaseContract(
                    model,
                    Server.MapPath("~/Attachments/Contract"));
                if (result.Succeeded)
                {
                    return RedirectToAction("Index");
                }

                AddOperationErrors(result);
            }

            return View(model);

        }

        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Case(int id)
        {

            var temp = _contractManagerService.GetCaseEligibleContract(id);
            if (temp != null)
            {
                return View(temp);
            }

            return RedirectToAction("CloseContract");
        }


        [NonAction]
        public ActionResult GetCase(int id)
        {
            var caseContract = _contractManagerService.GetCase(id);
            if (caseContract == null)
            {
                return RedirectToAction("Index");
            }

            return View(caseContract);
        }

        #endregion

        #region Terminate Contract

        [NonAction]
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult TerminateContract()
        {
            PopulateLookupOptions(ContractLookupMode.Occupied);
            return View();

        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Terminate(int id)
        {

            var model = _contractManagerService.BuildTerminationViewModel(id, DateTime.Now);
            if (model != null)
            {
                return View(model);
            }

            return NotFound();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Terminate(CreateTerminationViewModel terminationViewModel)
        {
            if (ModelState.IsValid)
            {
                var result = _contractManagerService.TerminateContract(terminationViewModel);
                if (result.Succeeded)
                {
                    return RedirectToAction("Get", new {id = terminationViewModel.ContractId});
                }

                AddOperationErrors(result);
            }

            terminationViewModel.Contract = _contractManagerService.Get(
                terminationViewModel.ContractId);
            return View("Terminate", terminationViewModel);

        }

        [NonAction]
        public ActionResult GetTerminate(int id)
        {
            var ter = _contractManagerService.GetTerminate(id);
            if (ter == null)
            {
                return RedirectToAction("Index");
            }

            return View(ter);
        }

        #endregion

        #endregion

        #region ExportFiles

        //[HttpGet]
        //public ActionResult ExportContract(int id)
        //{
        //    ReportDocument rd = new ReportDocument();
        //    rd.Load(Path.Combine(Server.MapPath("~/Reports/Contract.rpt")));
        //    rd.SetDataSource(new List<ReportContractViewModel>()
        //        {(_contractManagerService.Get(id).ContractViewModelToReportContractViewModel())});
        //    Response.Buffer = false;
        //    Response.ClearContent();
        //    Response.ClearHeaders();
        //    Stream str = rd.ExportToStream(CrystalDecisions.Shared.ExportFormatType.PortableDocFormat);
        //    str.Seek(0, SeekOrigin.Begin);
        //    string savedFileName =
        //        string.Format(
        //            $"Contract{DateTime.Now.ToShortDateString()}{DateTime.Now.Hour}{DateTime.Now.Minute}{DateTime.Now.Second}");
        //    return File(str, "application/pdf", savedFileName);
        //}

        /* TODO: ExportExcel disabled until Excel migration (HossamFullAuth.Services.Core.ExcelService excluded from build).
        public ActionResult ExportExcel(int id)
        {
            var contract = _contractManagerService.Get(id);
            if (contract != null)
            {
                Response.Buffer = false;
                Response.ClearContent();
                Response.ClearHeaders();
                string savedFileName =
                    string.Format(
                        $"Invoice Template{DateTime.Now.ToShortDateString()}{DateTime.Now.Hour}{DateTime.Now.Minute}{DateTime.Now.Second}.xlsx");
                return File(
                    ExcelService.ContractExcel(contract,
                        contract.TypeOfPayment == TypeOfPayment.Cheque
                            ? Server.MapPath("~/Files/file2.xlsx")
                            : Server.MapPath("~/Files/file1.xlsx")),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    savedFileName);
            }
            else
            {
                return null;

            }
        }
        */

        #endregion

        #region Return Json

        [HttpGet]
        public ActionResult GetUnit(int? id)
        {
            if (id == null || id == 0)
            {

                return Json("Try Again Later");
            }

            return Json(_contractManagerService.GetUnit((int) id));
        }

        [HttpGet]
        public ActionResult GetTenant(int? id)
        {
            if (id == null || id == 0)
            {

                return Json("Try Again Later");
            }

            return Json(_contractManagerService.GetTenant((int) id));

        }

        [HttpGet]
        [Compress]
        public async Task<JsonResult> GetAll(
            [FromServices] HossamFullAuth.Services.Pagination.CatalogIndexQuery lists,
            [FromServices] HossamFullAuth.Services.Pagination.ListPagination pagination,
            CancellationToken cancellationToken)
        {
            var result = await lists.ContractsAsync(cancellationToken);
            return Json(new { Items = result.Contracts, pagination.Model!.CurrentPage,
                pagination.Model.PageSize, pagination.Model.TotalRecords, pagination.Model.TotalPages });
        }

        [HttpGet]
        public ActionResult GetProject(int? id)
        {
            if (id == null || id == 0)
            {

                return Json("Try Again Later");
            }

            return Json(_contractManagerService.GetProject((int) id));

        }

        #endregion

        #region Return PartialView

        [HttpGet]
        public ActionResult GetAllEmptyUnit(int id)
        {
            return PartialView("_GetAllVacantsUnitPartialView", _contractManagerService.GetAllEmptyUnit(id));
        }

        [HttpGet]
        public ActionResult GetAllOccupiesUnitsByProject(int id)
        {
            return PartialView("_GetAllVacantsUnitPartialView",
                _contractManagerService.GetAllOccupiesUnitsByProject(id));
        }

        [HttpGet]
        public ActionResult GetAllUnit(int id)
        {
            return PartialView("_GetAllVacantsUnitPartialView", _contractManagerService.GetAllUnitByProjectId(id));
        }

        [NonAction]
        [HttpGet]
        public ActionResult GetContract(int tenant, int unit, string tawtheeqNo, string status)
        {
            if (tawtheeqNo != "0")
            {
                return PartialView("_GetContractPartialView",
                    _contractManagerService.Search(tawtheeqNo.Trim(), status));
            }

            return PartialView("_GetContractPartialView", _contractManagerService.Search(tenant, unit, status));

        }

        [NonAction]
        public ActionResult GetDepositChequeView()
        {
            return PartialView("GetDepositChequeView");

        }

        [NonAction]
        public ActionResult GetDepositChequeWithOutDateView()
        {

            return PartialView("GetDepositChequeWithOutDateView");

        }

        [NonAction]
        public ActionResult GetDepositCashView()
        {
            return PartialView("GetDepositCashView");
        }

        #endregion

        private ContractPaymentScheduleSubmission ReadPaymentSchedule() => new(
            Request.Form["item.Id"].ToArray(),
            Request.Form["item.Date"].ToArray(),
            Request.Form["item.Amount"].ToArray(),
            Request.Form["item.Type"].ToArray(),
            Request.Form["item.State"].ToArray(),
            Request.Form["item.Chqeue.BankName"].ToArray(),
            Request.Form["item.Chqeue.ChequeNo"].ToArray(),
            Request.Form["existingPayment.Id"].ToArray(),
            Request.Form["existingPayment.Version"].ToArray());

        private void AddOperationErrors(ContractOperationResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(error.Field, error.Message);
            }
        }

        private void PopulateLookupOptions(ContractLookupMode mode)
        {
            var options = _contractManagerService.GetLookupOptions(mode);
            var firstProjectId = options.Projects.FirstOrDefault()?.Id;
            ViewBag.projects = new SelectList(options.Projects, "Id", "Name", firstProjectId);
            ViewBag.units = new SelectList(options.Units, "Id", "Name");
            ViewBag.tenants = new SelectList(options.Tenants, "Id", "Name");
        }

    }
}
