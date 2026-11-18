using HossamFullAuth.Security;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.ViewModels.Expenses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Expenses;

[Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
[Route("Expenses")]
public sealed class ExpensesController(
    IExpenseQueryService expenses,
    IExpenseOperationsService operations,
    IFileStorageService fileStorage) : Controller
{
    [HttpGet("FromRequest/{requestId:int}")]
    public async Task<IActionResult> FromRequest(int requestId, CancellationToken cancellationToken)
    {
        var page = await operations.GetRequestExpenseAsync(requestId, cancellationToken);
        return page == null ? NotFound() : View(page);
    }

    [HttpPost("FromRequest/{requestId:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> FromRequest(int requestId,
        [Bind(Prefix = "Form")] RecordRequestExpenseViewModel form, CancellationToken cancellationToken)
    {
        var page = await operations.GetRequestExpenseAsync(requestId, cancellationToken);
        if (page == null) return NotFound();
        if (ModelState.IsValid)
        {
            var result = await operations.RecordRequestExpenseAsync(requestId, form, cancellationToken);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Expense recorded as unpaid. Review it before using the existing payment workflow.";
                return RedirectToAction(nameof(Details), new { id = result.ExpenseId });
            }
            ModelState.AddModelError(string.Empty, result.Error ?? "Expense could not be recorded.");
        }
        page.Form = form;
        return View(page);
    }

    [HttpGet("ExportExcel")]
    public async Task<IActionResult> ExportExcel([FromQuery] ExpenseIndexQuery query, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(query.Source) || !Enum.IsDefined(query.Status))
            return BadRequest(ModelState);
        var page = await expenses.GetIndexAsync(query, cancellationToken, paginate: false);
        return File(HossamFullAuth.Services.Export.ListExcelExport.Expenses(page.Expenses),
            HossamFullAuth.Services.Export.ListExcelExport.ContentType, "Expenses.xlsx");
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] ExpenseIndexQuery query,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(query.Source) || !Enum.IsDefined(query.Status))
            return BadRequest();
        return View(await expenses.GetIndexAsync(query, cancellationToken));
    }

    [HttpGet("Details/{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var model = await expenses.GetDetailsAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet("Edit/{id:int}")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await expenses.GetEditPageAsync(id, cancellationToken: cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost("Edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind(Prefix = "Form")] EditExpenseOperationViewModel form,
        CancellationToken cancellationToken)
    {
        form.Id = id;
        if (!ModelState.IsValid)
            return await EditViewAsync(id, form, cancellationToken);

        var result = operations.Edit(form);
        if (!result.Succeeded)
            return await OperationFailureAsync(result, () => EditViewAsync(id, form, cancellationToken));

        TempData["SuccessMessage"] = "Expense updated successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet("{id:int}/Pay")]
    public async Task<IActionResult> Pay(int id, CancellationToken cancellationToken)
    {
        var model = await expenses.GetPayPageAsync(id, cancellationToken: cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost("{id:int}/Pay")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(
        int id,
        [Bind(Prefix = "Form")] ClearExpenseOperationViewModel form,
        CancellationToken cancellationToken)
    {
        form.Id = id;
        if (!ModelState.IsValid)
            return await PayViewAsync(id, form, cancellationToken);

        var result = operations.Clear(form);
        if (!result.Succeeded)
            return await OperationFailureAsync(result, () => PayViewAsync(id, form, cancellationToken));

        TempData["SuccessMessage"] = "Expense paid successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet("{id:int}/ReversePayment")]
    public async Task<IActionResult> ReversePayment(int id, CancellationToken cancellationToken)
    {
        var model = await expenses.GetReversePaymentPageAsync(id, cancellationToken: cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost("{id:int}/ReversePayment")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReversePayment(
        int id,
        [Bind(Prefix = "Form")] UnclearExpenseOperationViewModel form,
        CancellationToken cancellationToken)
    {
        form.Id = id;
        var result = operations.Unclear(form);
        if (!result.Succeeded)
            return await OperationFailureAsync(
                result,
                async () =>
                {
                    var page = await expenses.GetReversePaymentPageAsync(id, form, cancellationToken);
                    return page is null ? NotFound() : View(nameof(ReversePayment), page);
                });

        TempData["SuccessMessage"] = "Payment reversed successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet("{id:int}/Attachments/{attachmentType}")]
    public async Task<IActionResult> DownloadAttachment(
        int id,
        string attachmentType,
        CancellationToken cancellationToken)
    {
        if (!TryParseAttachmentType(attachmentType, out var type)) return NotFound();
        var attachment = await expenses.GetAttachmentAsync(id, type, cancellationToken);
        if (attachment is null) return NotFound();

        var storedFile = fileStorage.OpenRead(attachment.StorageKey);
        if (storedFile is null) return NotFound();
        var extension = Path.GetExtension(storedFile.FileName);
        var label = type == ExpenseAttachmentType.Receipt ? "receipt" : "approval";
        return File(
            storedFile.Stream,
            storedFile.ContentType,
            $"expense-{attachment.ExpenseReference}-{label}{extension}");
    }

    private static bool TryParseAttachmentType(
        string value,
        out ExpenseAttachmentType attachmentType)
    {
        if (string.Equals(value, "receipt", StringComparison.OrdinalIgnoreCase))
        {
            attachmentType = ExpenseAttachmentType.Receipt;
            return true;
        }
        if (string.Equals(value, "approval", StringComparison.OrdinalIgnoreCase))
        {
            attachmentType = ExpenseAttachmentType.Approval;
            return true;
        }

        attachmentType = default;
        return false;
    }

    private async Task<IActionResult> EditViewAsync(
        int id,
        EditExpenseOperationViewModel form,
        CancellationToken cancellationToken)
    {
        var page = await expenses.GetEditPageAsync(id, form, cancellationToken);
        return page is null ? NotFound() : View(nameof(Edit), page);
    }

    private async Task<IActionResult> PayViewAsync(
        int id,
        ClearExpenseOperationViewModel form,
        CancellationToken cancellationToken)
    {
        var page = await expenses.GetPayPageAsync(id, form, cancellationToken);
        return page is null ? NotFound() : View(nameof(Pay), page);
    }

    private async Task<IActionResult> OperationFailureAsync(
        ExpenseOperationResult result,
        Func<Task<IActionResult>> render)
    {
        if (result.Status == ExpenseOperationStatus.NotFound) return NotFound();
        ModelState.AddModelError(string.Empty, result.Error ?? "The operation could not be completed.");
        return await render();
    }
}
