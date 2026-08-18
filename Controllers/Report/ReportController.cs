using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc; 
using HossamFullAuth .Models;
using HossamFullAuth .Models.Enums;
using HossamFullAuth .Services.Contract;
using HossamFullAuth .Services.Core;
using HossamFullAuth .Services.Payment;
using HossamFullAuth .Services.Project;
using HossamFullAuth .ViewModels.Report;

namespace HossamFullAuth .Controllers.Report
{
    [Authorize]
    public class ReportController : Controller
    {
        private readonly IContractManagerService _contractManagerService;
        private readonly IPaymentManagerService _paymentManagerService;
        private readonly IProjectManagerService _projectManagerService;

        public ReportController(
            IContractManagerService contractManagerService,
            IPaymentManagerService paymentManagerService,
            IProjectManagerService projectManagerService)
        {
            _contractManagerService = contractManagerService;
            _paymentManagerService = paymentManagerService;
            _projectManagerService = projectManagerService;
        }

        #region Actions

        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Index()
        {
            ViewBag.projects = new SelectList(_projectManagerService.GetAllProjects(), "Id", "Name");
            return View();
        }
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Monthly2()
        {
            ViewBag.projects = new SelectList(_projectManagerService.GetAllProjects(), "Id", "Name");
            return View();
        }
        [HttpGet]
        [Authorize(Roles = RoleName.All)]
        public ActionResult Monthly()
        {
            ViewBag.projects = new SelectList(_projectManagerService.GetAllProjects(), "Id", "Name");
            return View();
        }



        #endregion

        #region Json

        #endregion

        #region PartialView

        #endregion

        #region Files

        /* TODO: MonthlyReport/Main/Monthly2Report Excel export disabled until Excel migration (HossamFullAuth.Services.Core.ExcelService, MainReportExcel excluded from build).
        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public ActionResult MonthlyReport(int ProjectId)
        {
            if (ProjectId != 0)
            {
                DateTime fromDateTime = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
                DateTime toDateTime = fromDateTime.AddMonths(1).AddDays(-1);
                var payments =
                    _paymentManagerService.GetAllPaymentsInDate(DateTime.Now.AddMonths(-1).Month, DateTime.Now.Month,
                        ProjectId);
                var pending = payments
                    .Where(l => l.State == State.PendingPayment && l.Date <= DateTime.Parse(DateTime.Now.ToShortDateString())).OrderBy(l => l.Date)
                    .ToList();
                var anotherPending = payments
                    .Where(l => l.State == State.PendingPayment && l.Date > DateTime.Parse(DateTime.Now.ToShortDateString())).OrderBy(l => l.Date)
                    .ToList();

                var clear = payments.Where(l => l.State == State.ClearPayment &&
                                                l.Date.Month == DateTime.Now.AddMonths(-1).Month &&
                                                l.Date.Year == DateTime.Now.AddMonths(-1).Year).OrderBy(l => l.Date)
                    .ToList();
                var bounce = payments.Where(l => l.State == State.BouncePayment).OrderBy(l => l.Date)
                    .ToList();
                var contractsWillEnd =
                    _contractManagerService
                        .GetAllContractsWillCloseByProjectId(DateTime.Now, DateTime.Now.AddMonths(1), ProjectId)
                        .OrderBy(l => l.EndDate).ToList();
                var contractRenewed =
                    _contractManagerService.GetAllRenewedContract(DateTime.Now.AddMonths(-1), ProjectId)
                        .OrderBy(l => l.StartDate).ToList();
                Response.Buffer = false;
                Response.ClearContent();
                Response.ClearHeaders();
                string savedFileName =
                    string.Format(
                        $"Monthly Report{DateTime.Now.ToShortDateString()}{DateTime.Now.Hour}{DateTime.Now.Minute}{DateTime.Now.Second}.xlsx");
                return File(
                    ExcelService.WeeklyReportExcel(pending, clear, bounce, contractRenewed, contractsWillEnd,
                        anotherPending,
                        _projectManagerService.Get(ProjectId).Name,
                        Server.MapPath("~/Files/weekly.xlsx")),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    savedFileName);
            }
            else
            {
                return RedirectToAction("Monthly");
            }
        }

        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public void Main(CreateMainReportViewModel model)
        {
            if (ModelState.IsValid && model.ProjectId != 0 && model.StartDate < model.EndDate)
            {
                model.StartDate = new DateTime(model.StartDate.Year, 01, 01);
                Response.ClearContent();
                Response.BinaryWrite(new MainReportExcel().GenerateExcel(model));
                Response.AddHeader("content-disposition",
                    $"attachment; filename=Report-{DateTime.Now.Year}-{DateTime.Now.Month}-{DateTime.Now.Day}-{DateTime.Now.Hour}-{DateTime.Now.Minute}-{DateTime.Now.Second}.xlsx");
                Response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                Response.Flush();
                Response.End();
            }

        }
        [HttpPost]
        [Authorize(Roles = RoleName.All)]
        [ValidateAntiForgeryToken]
        public void Monthly2Report(CreateMainReportViewModel model)
        {
            if (ModelState.IsValid && model.ProjectId != 0 && model.StartDate < model.EndDate)
            {
                Response.ClearContent();
                Response.BinaryWrite(new MainReportExcel().GenerateMonthly2ReportExcel(model));
                Response.AddHeader("content-disposition",
                    $"attachment; filename=Report-{DateTime.Now.Year}-{DateTime.Now.Month}-{DateTime.Now.Day}-{DateTime.Now.Hour}-{DateTime.Now.Minute}-{DateTime.Now.Second}.xlsx");
                Response.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                Response.Flush();
                Response.End();
            }

        }
        */

        #endregion
    }
}
