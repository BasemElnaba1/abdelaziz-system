using HossamFullAuth.Security;
using HossamFullAuth.Services.Request;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.UI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Request;

[Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
[Route("ServiceRequestQueue")]
public sealed class RequestQueueController(IServiceRequestWorkflowService workflow, HossamFullAuth.Services.Expenses.IExpenseOperationsService expenseOperations, HossamFullAuth.Services.Pagination.ListPagination pagination) : Controller
{
    [HttpGet("{id:int}/Photo/{index:int}")]
    public async Task<IActionResult> Photo(int id, int index)
    {
        var file = await workflow.OpenPhotoAsync(id, index, HttpContext.RequestAborted);
        return file == null ? NotFound() : File(file.Stream, file.ContentType);
    }
    [HttpPost("{id:int}/ApproveCost"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveCost(int id, Guid version)
    {
        var result = await workflow.ApproveCostAsync(id, version, HttpContext.RequestAborted);
        if (result.NotFound) return NotFound();
        if (!result.Succeeded) return UnprocessableEntity(result.Error);
        return RedirectToAction(nameof(Review), new { id });
    }
    [HttpPost("{id:int}/Supervise"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Supervise(int id, Guid version, int categoryId, HossamFullAuth.Models.Enums.CoverageType coverage, string? notes)
    {
        var result = await workflow.SuperviseAsync(id, version, categoryId, coverage, notes, HttpContext.RequestAborted);
        if (result.NotFound) return NotFound();
        if (!result.Succeeded) return await ReviewWithError(id, result.Error!);
        return RedirectToAction(nameof(Review), new { id });
    }
    [HttpGet("ExportExcel")]
    public async Task<IActionResult> ExportExcel()
    {
        var rows = await workflow.GetEmployeeQueueAsync(HttpContext.RequestAborted, paginate: false);
        return File(HossamFullAuth.Services.Export.ListExcelExport.Requests(RequestQueuePresentation.Build(rows, pagination).Requests),
            HossamFullAuth.Services.Export.ListExcelExport.ContentType, "Requests.xlsx");
    }

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        SetNavigation();
        var display = RequestQueuePresentation.Build(await workflow.GetEmployeeQueueAsync(HttpContext.RequestAborted, paginate: false), pagination);
        pagination.Set(display.Requests.Count);
        return View(display with { Requests = display.Requests.Skip((pagination.Model!.CurrentPage - 1) * pagination.PageSize).Take(pagination.PageSize).ToList() });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Review(int id)
    {
        var request = await workflow.GetEmployeeReviewAsync(id, HttpContext.RequestAborted);
        if (request == null)
            return NotFound();
        SetNavigation();
        request.Financials = await expenseOperations.GetRequestExpenseAsync(id, HttpContext.RequestAborted);
        return View(request);
    }

    [HttpPost("{id:int}/BeginReview")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BeginReview(int id, RequestTransitionViewModel model)
    {
        if (id != model.RequestId)
            return BadRequest();

        var result = await workflow.MoveUnderReviewAsync(id, HttpContext.RequestAborted, model.Version);
        if (result.NotFound)
            return NotFound();
        if (!result.Succeeded)
            return await ReviewWithError(id, result.Error ?? "The request could not move under review.");

        TempData["SuccessMessage"] = "Request is now under review.";
        return RedirectToAction(nameof(Review), new { id });
    }

    [HttpPost("{id:int}/Approve")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, RequestTransitionViewModel model)
    {
        if (id != model.RequestId)
            return BadRequest();

        var result = await workflow.ApproveAsync(id, HttpContext.RequestAborted, model.Version);
        if (result.NotFound)
            return NotFound();
        if (!result.Succeeded)
            return await ReviewWithError(id, result.Error ?? "The request could not be approved.");

        TempData["SuccessMessage"] = "Request approved. Select an eligible supplier to continue.";
        return RedirectToAction(nameof(Review), new { id });
    }

    [HttpPost("{id:int}/Reject")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, RequestRejectionViewModel model)
    {
        if (id != model.RequestId)
            return BadRequest();

        if (!ModelState.IsValid)
            return await ReviewWithError(id, "Enter a clear rejection reason.");

        var result = await workflow.RejectAsync(
            id, model.RejectionReason, HttpContext.RequestAborted, model.Version);
        if (result.NotFound)
            return NotFound();
        if (!result.Succeeded)
            return await ReviewWithError(id, result.Error ?? "The request could not be rejected.");

        TempData["SuccessMessage"] = "Request rejected.";
        return RedirectToAction(nameof(Review), new { id });
    }

    [HttpPost("{id:int}/AssignSupplier")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignSupplier(int id, RequestSupplierAssignmentViewModel model)
    {
        if (id != model.RequestId)
            return BadRequest();

        if (!ModelState.IsValid || !model.SupplierId.HasValue)
            return await ReviewWithError(id, "Select a supplier.");

        var result = await workflow.AssignSupplierAsync(
            id, model.SupplierId.Value, HttpContext.RequestAborted, model.Version);
        if (result.NotFound)
            return NotFound();
        if (!result.Succeeded)
            return await ReviewWithError(id, result.Error ?? "The supplier could not be assigned.");

        TempData["SuccessMessage"] = "Supplier assigned.";
        return RedirectToAction(nameof(Review), new { id });
    }

    [HttpPost("{id:int}/StartProgress"), ValidateAntiForgeryToken]
    public IActionResult StartProgress(int id, RequestTransitionViewModel model) => BadRequest("The assigned supplier must start work.");

    [HttpPost("{id:int}/Complete"), ValidateAntiForgeryToken]
    public Task<IActionResult> Complete(int id, RequestVerificationViewModel model) => Verify(id, model, true);

    [HttpPost("{id:int}/ReturnToSupplier"), ValidateAntiForgeryToken]
    public Task<IActionResult> ReturnToSupplier(int id, RequestVerificationViewModel model) => Verify(id, model, false);

    private async Task<IActionResult> Verify(int id, RequestVerificationViewModel model, bool confirm)
    {
        if (id != model.RequestId) return BadRequest();
        var result = await workflow.VerifySupplierWorkAsync(id, model.Version, confirm, model.ReturnReason, HttpContext.RequestAborted);
        if (result.NotFound) return NotFound();
        if (!result.Succeeded) return await ReviewWithError(id, result.Error ?? "Verification could not be saved.");
        TempData["SuccessMessage"] = confirm ? "Completion verified." : "Work returned to the supplier for correction.";
        return RedirectToAction(nameof(Review), new { id });
    }

    [HttpGet("{id:int}/WorkAttachment/{entryId:int}")]
    public async Task<IActionResult> WorkAttachment(int id, int entryId, bool invoice = false)
    {
        var file = await workflow.OpenEmployeeWorkAttachmentAsync(id, entryId, invoice, HttpContext.RequestAborted);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return file == null ? NotFound() : File(file.Stream, file.ContentType);
    }

    [HttpGet("{id:int}/Attachment")]
    public async Task<IActionResult> Attachment(int id)
    {
        var file = await workflow.OpenEmployeeAttachmentAsync(id, HttpContext.RequestAborted);
        return file == null
            ? NotFound()
            : File(file.Stream, file.ContentType, file.FileName);
    }

    private void SetNavigation() => ViewData["TopNavbarModel"] = new TopNavbarModel
    {
        BrandTitle = "EstatePro",
        BrandSubtitle = "Management",
        BrandController = "Dashboard",
        BrandAction = "Index",
        NavItems = DashboardNavigation.Create("RequestQueue")
    };

    private async Task<IActionResult> ReviewWithError(int id, string error)
    {
        ModelState.AddModelError(string.Empty, error);
        var refreshed = await workflow.GetEmployeeReviewAsync(id, HttpContext.RequestAborted);
        if (refreshed == null)
            return NotFound();
        SetNavigation();
        refreshed.Financials = await expenseOperations.GetRequestExpenseAsync(id, HttpContext.RequestAborted);
        return View("Review", refreshed);
    }
}
