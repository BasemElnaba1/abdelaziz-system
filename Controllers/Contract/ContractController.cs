using HossamFullAuth .Models;
using HossamFullAuth .Services.Contract;
using HossamFullAuth .ViewModels.CloseContract;
using HossamFullAuth .ViewModels.Contract;
using HossamFullAuth .ViewModels.Payment;
using HossamFullAuth .ViewModels.Termination;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using HossamFullAuth.Data;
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
        public async Task<ActionResult> Create(int? unitId = null)
        {
            var occupancySync = HttpContext?.RequestServices.GetService<HossamFullAuth.Services.Unit.IUnitOccupancySyncService>();
            if (occupancySync != null)
            {
                await occupancySync.ReleaseExpiredUnitsAsync(HttpContext!.RequestAborted);
            }

            var preparation = _contractManagerService.PrepareCreate(DateTime.Now);
            if (preparation.Model != null)
            {
                if (unitId.HasValue)
                {
                    var db = HttpContext?.RequestServices.GetService<AppDbContext>();
                    var targetUnit = db == null
                        ? null
                        : await db.Units
                            .AsNoTracking()
                            .FirstOrDefaultAsync(unit => !unit.IsDeleted
                                                    && unit.Id == unitId.Value
                                                    && unit.State == UnitState.Vacant,
                                HttpContext!.RequestAborted);
                    if (targetUnit != null)
                    {
                        preparation.Model.UnitId = targetUnit.Id;
                        preparation.Model.Unit = new HossamFullAuth.ViewModels.Unit.ViewUnitViewModel
                        {
                            Id = targetUnit.Id,
                            ProjectId = targetUnit.ProjectId
                        };
                        _contractManagerService.PrepareCreateViewModel(preparation.Model);
                    }
                }

                PopulateInvoiceLookup(preparation.Model);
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
            PopulateInvoiceLookup(contract);
            return View(contract);
        }

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public async Task<ActionResult> PrintInvoice(
            int id,
            [FromServices] AppDbContext db,
            [FromServices] IConfiguration configuration,
            bool autoprint = false,
            CancellationToken cancellationToken = default)
        {
            var contract = _contractManagerService.Get(id);
            if (contract == null)
            {
                return NotFound();
            }

            var projectId = contract.Unit?.ProjectId ?? 0;
            var projectEntity = projectId > 0
                ? await db.Projects
                    .AsNoTracking()
                    .Include(project => project.Owner)
                    .Include(project => project.ProjectOwners)
                        .ThenInclude(ownership => ownership.Owner)
                    .FirstOrDefaultAsync(project => project.Id == projectId && !project.IsDeleted, cancellationToken)
                : null;

            var (ownerName, ownerPhone) = ContractInvoicePrintViewModel.ResolveOwners(projectEntity);
            var companyName = configuration["Company:Name"];
            if (string.IsNullOrWhiteSpace(companyName))
            {
                companyName = ContractInvoicePrintViewModel.DefaultCompanyName;
            }

            var chequeRows = contract.Payments
                .Where(payment => payment.TypeOfPayment == TypeOfPayment.Cheque)
                .OrderBy(payment => payment.Date)
                .ThenBy(payment => payment.Id)
                .Select((payment, index) => new ContractInvoiceChequeRow(
                    index + 1,
                    !string.IsNullOrWhiteSpace(payment.Chqeue?.ChequeNo)
                        ? payment.Chqeue!.ChequeNo
                        : (payment.ScheduledChequeNumber ?? string.Empty),
                    payment.Date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture),
                    $"AED {payment.Amount.ToString("N2", CultureInfo.InvariantCulture)}",
                    !string.IsNullOrWhiteSpace(payment.Chqeue?.BankName)
                        ? payment.Chqeue!.BankName
                        : (payment.ScheduledChequeBankName ?? string.Empty)))
                .ToList();

            var allUnitNames = new List<string>();
            if (!string.IsNullOrWhiteSpace(contract.Unit?.Name))
            {
                allUnitNames.Add(contract.Unit.Name.Trim());
            }
            foreach (var extraUnit in contract.AdditionalUnits)
            {
                if (!string.IsNullOrWhiteSpace(extraUnit.Name))
                {
                    allUnitNames.Add(extraUnit.Name.Trim());
                }
            }

            var model = new ContractInvoicePrintViewModel
            {
                ContractId = contract.Id,
                AutoPrint = autoprint,
                CompanyName = companyName.Trim(),
                OwnerName = ownerName,
                OwnerPhone = ownerPhone,
                TenantName = contract.Tenant?.Name ?? string.Empty,
                TenantPhone = contract.Tenant?.PhoneNo ?? string.Empty,
                UnitNumber = string.Join(", ", allUnitNames),
                PropertyNameLocation = ContractInvoicePrintViewModel.FormatPropertyLocation(
                    projectEntity?.Name ?? contract.Unit?.Project?.Name,
                    projectEntity?.Address ?? contract.Unit?.Project?.Address,
                    projectEntity?.Emirates ?? contract.Unit?.Project?.Emirates),
                StartDate = contract.StartDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture),
                EndDate = contract.EndDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture),
                IssueDate = contract.CreateDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture),
                Cheques = ContractInvoicePrintViewModel.BuildRows(chequeRows)
            };

            return View(model);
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
            Request.Form["existingPayment.Version"].ToArray(),
            Request.Form["item.TypeOfPayment"].ToArray(),
            Request.Form["item.Transfer.ReferenceNumber"].ToArray());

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

        private void PopulateInvoiceLookup(CreateContractViewModel model)
        {
            var services = HttpContext?.RequestServices;
            var configuration = services?.GetService<IConfiguration>();
            var companyName = configuration?["Company:Name"];
            if (string.IsNullOrWhiteSpace(companyName))
            {
                companyName = ContractInvoicePrintViewModel.DefaultCompanyName;
            }
            companyName = companyName.Trim();
            ViewData["CompanyName"] = companyName;

            var db = services?.GetService<AppDbContext>();
            if (db == null)
            {
                ViewData["ContractInvoiceLookupJson"] = JsonSerializer.Serialize(new
                {
                    companyName,
                    projects = new Dictionary<int, object>(),
                    tenants = new Dictionary<int, object>()
                });
                return;
            }

            var projectIds = model.ProjectOptions
                .Select(project => project.Id)
                .Distinct()
                .ToList();

            var projects = projectIds.Count == 0
                ? new Dictionary<int, object>()
                : db.Projects
                    .AsNoTracking()
                    .Include(project => project.Owner)
                    .Include(project => project.ProjectOwners)
                        .ThenInclude(ownership => ownership.Owner)
                    .Where(project => !project.IsDeleted && projectIds.Contains(project.Id))
                    .ToList()
                    .ToDictionary(
                        project => project.Id,
                        project =>
                        {
                            var (ownerName, ownerPhone) = ContractInvoicePrintViewModel.ResolveOwners(project);
                            return (object)new
                            {
                                name = project.Name ?? string.Empty,
                                location = ContractInvoicePrintViewModel.FormatPropertyLocation(
                                    project.Name,
                                    project.Address,
                                    project.Emirates),
                                ownerName,
                                ownerPhone
                            };
                        });

            var tenants = db.Tenants
                .AsNoTracking()
                .Where(tenant => !tenant.IsDeleted)
                .ToList()
                .ToDictionary(
                    tenant => tenant.Id,
                    tenant => (object)new
                    {
                        name = $"{tenant.FirstName} {tenant.LastName}".Trim(),
                        phone = tenant.PhoneNo ?? string.Empty
                    });

            ViewData["ContractInvoiceLookupJson"] = JsonSerializer.Serialize(new
            {
                companyName,
                projects,
                tenants
            });
        }

        [HttpGet]
        [Authorize(Policy = HossamFullAuth.Security.AuthorizationPolicies.AdministratorsAndEmployees)]
        public async Task<IActionResult> EscalateToLegalPreview(
            int id,
            [FromServices] IContractLifecycleService lifecycleService,
            CancellationToken cancellationToken)
        {
            var preview = await lifecycleService.GetEscalateToLegalPreviewAsync(id, cancellationToken);
            return preview == null ? NotFound() : Json(preview);
        }

        [HttpPost]
        [Authorize(Policy = HossamFullAuth.Security.AuthorizationPolicies.AdministratorsAndEmployees)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EscalateToLegal(
            EscalateToLegalInput input,
            [FromServices] IContractLifecycleService lifecycleService,
            CancellationToken cancellationToken)
        {
            var result = await lifecycleService.EscalateToLegalAsync(input, cancellationToken);
            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Get), new { id = input.ContractId });
        }

        [HttpGet]
        [Authorize(Policy = HossamFullAuth.Security.AuthorizationPolicies.AdministratorsAndEmployees)]
        public async Task<IActionResult> EarlyTerminationPreview(
            int id,
            DateTime actualTerminationDate,
            [FromServices] IContractLifecycleService lifecycleService,
            CancellationToken cancellationToken)
        {
            var effectiveDate = actualTerminationDate == default ? DateTime.Today : actualTerminationDate.Date;
            var preview = await lifecycleService.PreviewEarlyTerminationAsync(id, effectiveDate, cancellationToken);
            return preview == null ? NotFound() : Json(preview);
        }

        [HttpPost]
        [Authorize(Policy = HossamFullAuth.Security.AuthorizationPolicies.AdministratorsAndEmployees)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TerminateEarly(
            EarlyTerminationInput input,
            [FromServices] IContractLifecycleService lifecycleService,
            CancellationToken cancellationToken)
        {
            var result = await lifecycleService.TerminateEarlyAsync(input, cancellationToken);
            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Get), new { id = input.ContractId });
        }

    }
}
