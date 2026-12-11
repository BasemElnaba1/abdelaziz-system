using HossamFullAuth.Security;
using HossamFullAuth.Services.Report;
using HossamFullAuth.ViewModels.Report;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Report;

[Authorize(Roles = RoleName.All)]
public sealed class ReportController : Controller
{
    private readonly IMainReportService _mainReportService;

    public ReportController(IMainReportService mainReportService)
    {
        _mainReportService = mainReportService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        [Bind(Prefix = "Filters")] MainReportFilterViewModel filters)
    {
        var isInitialRequest = Request.Query.Count == 0;
        if (isInitialRequest)
        {
            filters.FromDate = new DateTime(DateTime.Today.Year, 1, 1);
            filters.ToDate = new DateTime(DateTime.Today.Year, 12, 31);
            ModelState.Clear();
        }

        var includeReport = !isInitialRequest && ModelState.IsValid;
        try
        {
            return View(await _mainReportService.BuildPageAsync(
                filters,
                includeReport,
                HttpContext.RequestAborted));
        }
        catch (KeyNotFoundException exception)
        {
            ModelState.AddModelError("Filters.ProjectId", exception.Message);
            return View(await _mainReportService.BuildPageAsync(
                filters,
                false,
                HttpContext.RequestAborted));
        }
    }

    [HttpGet]
    public async Task<IActionResult> ExportExcel(
        [Bind(Prefix = "Filters")] MainReportFilterViewModel filters)
    {
        if (!ModelState.IsValid)
        {
            return await InvalidFilter(filters);
        }

        try
        {
            var export = await _mainReportService.ExportExcelAsync(
                filters,
                HttpContext.RequestAborted);
            return File(export.Content, export.ContentType, export.FileName);
        }
        catch (KeyNotFoundException exception)
        {
            ModelState.AddModelError("Filters.ProjectId", exception.Message);
            return await InvalidFilter(filters);
        }
    }

    [HttpGet]
    public async Task<IActionResult> ExportPdf(
        [Bind(Prefix = "Filters")] MainReportFilterViewModel filters)
    {
        if (!ModelState.IsValid)
        {
            return await InvalidFilter(filters);
        }

        try
        {
            var export = await _mainReportService.ExportPdfAsync(
                filters,
                HttpContext.RequestAborted);
            return File(export.Content, export.ContentType, export.FileName);
        }
        catch (KeyNotFoundException exception)
        {
            ModelState.AddModelError("Filters.ProjectId", exception.Message);
            return await InvalidFilter(filters);
        }
    }

    [HttpGet]
    public async Task<IActionResult> PropertyAccounts(
        int? projectId,
        HossamFullAuth.Models.Enums.PropertyAccountType? accountType,
        DateTime? fromDate,
        DateTime? toDate,
        [FromServices] HossamFullAuth.Services.Accounts.IPropertyBankAccountService propertyBankAccountService)
    {
        var model = await propertyBankAccountService.GetAccountsReportAsync(
            projectId, accountType, fromDate, toDate, HttpContext.RequestAborted);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Unit(
        int id,
        [Bind(Prefix = "Filters")] UnitFinancialHistoryFilterViewModel filters)
    {
        filters.UnitId = id;
        ModelState.Remove("Filters.UnitId");

        try
        {
            if (!ModelState.IsValid)
            {
                var allTime = await _mainReportService.BuildUnitFinancialHistoryAsync(
                    new UnitFinancialHistoryFilterViewModel { UnitId = id },
                    HttpContext.RequestAborted);
                return View(allTime);
            }

            return View(await _mainReportService.BuildUnitFinancialHistoryAsync(
                filters,
                HttpContext.RequestAborted));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    private async Task<IActionResult> InvalidFilter(MainReportFilterViewModel filters)
    {
        Response.StatusCode = StatusCodes.Status400BadRequest;
        return View("Index", await _mainReportService.BuildPageAsync(
            filters,
            false,
            HttpContext.RequestAborted));
    }
}
