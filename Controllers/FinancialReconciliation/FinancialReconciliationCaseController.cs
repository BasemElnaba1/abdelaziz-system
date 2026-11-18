using HossamFullAuth.Security;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Services.FinancialReconciliation;
using HossamFullAuth.ViewModels.FinancialReconciliation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.FinancialReconciliation;

[Authorize(Policy = AuthorizationPolicies.AdministratorsOnly)]
[Route("FinancialReconciliation/Cases")]
public sealed class FinancialReconciliationCaseController : Controller
{
    private readonly IFinancialReconciliationCaseService _service;
    private readonly IFinancialReconciliationExecutionService _executionService;
    private readonly IFileStorageService _fileStorage;

    public FinancialReconciliationCaseController(
        IFinancialReconciliationCaseService service,
        IFinancialReconciliationExecutionService executionService,
        IFileStorageService fileStorage)
    {
        _service = service;
        _executionService = executionService;
        _fileStorage = fileStorage;
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var model = await _service.GetDetailsAsync(id, User.Identity?.Name, cancellationToken);
        return model == null ? NotFound() : View(model);
    }

    [HttpPost("Create/{paymentId:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int paymentId, CancellationToken cancellationToken)
    {
        var result = await _service.CreateAsync(paymentId, cancellationToken);
        if (result.Succeeded || result.Status == FinancialReconciliationCaseOperationStatus.DuplicateActiveCase)
            return RedirectToAction(nameof(Details), new { id = result.CaseId });
        TempData["ErrorMessage"] = result.Error;
        return RedirectToAction("Details", "FinancialReconciliation", new { id = paymentId });
    }

    [HttpPost("{id:int}/Decision")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateDecision(
        int id,
        [Bind(Prefix = "DecisionForm")] FinancialReconciliationDecisionForm form,
        CancellationToken cancellationToken)
    {
        form.CaseId = id;
        if (!ModelState.IsValid)
            return RedirectWithError(id, "Review the proposed decision fields and try again.");
        return RedirectFromResult(id, await _service.UpdateDecisionAsync(form, cancellationToken),
            "Draft decision saved.");
    }

    [HttpPost("{id:int}/Evidence")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddEvidence(
        int id,
        [Bind(Prefix = "EvidenceForm")] FinancialReconciliationEvidenceUploadForm form,
        CancellationToken cancellationToken)
    {
        form.CaseId = id;
        if (!ModelState.IsValid)
            return RedirectWithError(id, "Select an evidence type and supported file.");
        return RedirectFromResult(id, await _service.AddEvidenceAsync(form, cancellationToken),
            "Supporting evidence added.");
    }

    [HttpGet("{caseId:int}/Evidence/{evidenceId:int}")]
    public async Task<IActionResult> DownloadEvidence(
        int caseId,
        int evidenceId,
        CancellationToken cancellationToken)
    {
        var evidence = await _service.GetEvidenceAsync(caseId, evidenceId, cancellationToken);
        if (evidence == null) return NotFound();
        var storedFile = _fileStorage.OpenRead(evidence.StorageKey);
        if (storedFile == null) return NotFound();
        return File(storedFile.Stream, storedFile.ContentType, evidence.OriginalFileName);
    }

    [HttpPost("{id:int}/Submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(
        int id,
        [Bind(Prefix = "TransitionForm")] FinancialReconciliationTransitionForm form,
        CancellationToken cancellationToken)
    {
        form.CaseId = id;
        return RedirectFromResult(id, await _service.SubmitAsync(form, cancellationToken),
            "Case submitted for approval. No financial posting was made.");
    }

    [HttpPost("{id:int}/Approve")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(
        int id,
        [Bind(Prefix = "TransitionForm")] FinancialReconciliationTransitionForm form,
        CancellationToken cancellationToken)
    {
        form.CaseId = id;
        return RedirectFromResult(id, await _service.ApproveAsync(form, cancellationToken),
            "Decision approved — awaiting reconciliation execution. No financial posting was made.");
    }

    [HttpPost("{id:int}/Reject")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(
        int id,
        [Bind(Prefix = "RejectionForm")] FinancialReconciliationRejectionForm form,
        CancellationToken cancellationToken)
    {
        form.CaseId = id;
        if (!ModelState.IsValid)
            return RedirectWithError(id, "A meaningful rejection reason is required.");
        return RedirectFromResult(id, await _service.RejectAsync(form, cancellationToken),
            "Decision rejected. No financial data was changed.");
    }

    [HttpPost("{id:int}/Cancel")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(
        int id,
        [Bind(Prefix = "TransitionForm")] FinancialReconciliationTransitionForm form,
        CancellationToken cancellationToken)
    {
        form.CaseId = id;
        return RedirectFromResult(id, await _service.CancelAsync(form, cancellationToken),
            "Draft case cancelled. Its audit history was preserved.");
    }

    [HttpGet("{id:int}/Execution")]
    public async Task<IActionResult> ReviewExecution(int id, CancellationToken cancellationToken)
    {
        var model = await _executionService.GetPreviewAsync(id, User.Identity?.Name, cancellationToken);
        return model == null ? NotFound() : View(model);
    }

    [HttpPost("{id:int}/Execute")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Execute(
        int id,
        [Bind(Prefix = "Form")] FinancialReconciliationExecutionForm form,
        CancellationToken cancellationToken)
    {
        form.CaseId = id;
        if (!ModelState.IsValid)
            return RedirectWithError(id, "Explicit execution confirmation and current versions are required.");
        var result = await _executionService.ExecuteAsync(form, cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded
            ? "The approved reconciliation was executed atomically."
            : result.Error ?? "The reconciliation was not executed.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet("/FinancialReconciliation/History")]
    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        var model = await _executionService.GetHistoryAsync(User.Identity?.Name, cancellationToken);
        return View(model);
    }

    private IActionResult RedirectFromResult(
        int id,
        FinancialReconciliationCaseOperationResult result,
        string success)
    {
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded
            ? success
            : result.Error ?? "The case operation could not be completed.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private IActionResult RedirectWithError(int id, string error)
    {
        TempData["ErrorMessage"] = error;
        return RedirectToAction(nameof(Details), new { id });
    }
}
