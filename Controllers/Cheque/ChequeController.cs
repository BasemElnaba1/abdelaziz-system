using HossamFullAuth.Services.Cheques;
using HossamFullAuth.ViewModels.Cheque;
using Microsoft.AspNetCore.Mvc;
using HossamFullAuth.Services.FileStorage;

namespace HossamFullAuth.Controllers.Cheque;

[Authorize(Roles = RoleName.All)]
[Route("Payment/Cheques/[action]/{id?}", Order = 0)]
[Route("Cheque/[action]/{id?}", Order = 1)]
public class ChequeController : Controller
{
    private readonly IChequeManagerService _chequeManagerService;
    private readonly IFileStorageService _fileStorageService;

    public ChequeController(
        IChequeManagerService chequeManagerService,
        IFileStorageService fileStorageService)
    {
        _chequeManagerService = chequeManagerService;
        _fileStorageService = fileStorageService;
    }

    [HttpGet]
    public ActionResult Index(string? status)
    {
        var stage = status == "Withdrawn" ? "cleared" : status == "Returned" ? "returned" : "ready";
        return RedirectToAction("Index", "Payment", new { stage, status });
    }

    [HttpGet]
    public ActionResult Details(int id)
    {
        var cheque = _chequeManagerService.Get(id);
        return cheque == null ? NotFound() : View(cheque);
    }

    [HttpGet]
    public ActionResult Create()
    {
        return View(new CreateChequeViewModel { ReceivedDate = DateTime.Today });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult Create(CreateChequeViewModel viewModel)
    {
        if (ModelState.IsValid)
        {
            var chequeId = _chequeManagerService.Create(viewModel);
            if (chequeId.HasValue)
            {
                return RedirectToAction(nameof(Details), new { id = chequeId.Value });
            }

            ModelState.AddModelError(string.Empty, "The cheque could not be saved. Please try again.");
        }

        return View(viewModel);
    }

    [HttpGet]
    public ActionResult Edit(int id)
    {
        var cheque = _chequeManagerService.Get(id);
        if (cheque == null) return NotFound();
        if (!cheque.CanEditOriginalDetails)
        {
            TempData["ErrorMessage"] = "Cheque identity details cannot be edited after bank submission.";
            return RedirectToAction(nameof(Details), new { id });
        }
        return View(cheque);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult Edit(ViewChequeViewModel viewModel)
    {
        if (ModelState.IsValid)
        {
            if (_chequeManagerService.Edit(viewModel))
            {
                return RedirectToAction("Index", "Payment");
            }

            var current = _chequeManagerService.Get(viewModel.Id);
            if (current == null) return NotFound();
            TempData["ErrorMessage"] = current.CanEditOriginalDetails
                ? "The cheque could not be edited. Reload it and verify the linked Payment amount."
                : "Cheque identity details cannot be edited after bank submission.";
            return RedirectToAction("Index", "Payment");
        }

        return View(viewModel);
    }

    [HttpGet]
    public ActionResult SendToBank(int id) => WorkflowView(
        id,
        ChequeWorkflowOperation.SendToBank,
        nameof(SendToBank));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult SendToBank(ChequeWorkflowViewModel viewModel) => ProcessWorkflow(
        viewModel,
        ChequeWorkflowOperation.SendToBank,
        _chequeManagerService.SendToBank,
        nameof(SendToBank),
        "Cheque sent to bank successfully.");

    [HttpGet]
    public ActionResult MarkWithdrawn(int id) => WorkflowView(
        id,
        ChequeWorkflowOperation.Withdraw,
        nameof(MarkWithdrawn));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult MarkWithdrawn(ChequeWorkflowViewModel viewModel) => ProcessWorkflow(
        viewModel,
        ChequeWorkflowOperation.Withdraw,
        _chequeManagerService.MarkWithdrawn,
        nameof(MarkWithdrawn),
        "Cheque marked as withdrawn successfully.");

    [HttpGet]
    public ActionResult MarkReturned(int id) => WorkflowView(
        id,
        ChequeWorkflowOperation.Return,
        nameof(MarkReturned));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult MarkReturned(ChequeWorkflowViewModel viewModel) => ProcessWorkflow(
        viewModel,
        ChequeWorkflowOperation.Return,
        _chequeManagerService.MarkReturned,
        nameof(MarkReturned),
        "Cheque marked as returned.");

    [HttpGet]
    public ActionResult ClearBatch(int batchId, [FromQuery] int[] chequeIds)
    {
        var model = _chequeManagerService.GetBatchClearance(batchId, chequeIds);
        if (model != null) return View(model);
        TempData["ErrorMessage"] = "Select cheques in this batch that are still awaiting a bank result.";
        return RedirectToAction(nameof(BankBatchDetails), new { id = batchId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public ActionResult ClearBatch(BatchClearanceViewModel model)
    {
        if (ModelState.IsValid)
        {
            var result = _chequeManagerService.ClearBatch(model);
            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Succeeded
                ? $"{model.Cheques.Count} cheque(s) cleared successfully." : result.Error;
        }
        else TempData["ErrorMessage"] = "Select a valid clearance date and try again.";
        return RedirectToAction(nameof(BankBatchDetails), new { id = model.BatchId });
    }

    [HttpGet]
    public ActionResult CreateBankBatch([FromQuery] int[] chequeIds)
    {
        var model = _chequeManagerService.GetCreateBankBatch(chequeIds, DateTime.Today);
        if (model == null)
        {
            TempData["ErrorMessage"] = "Select eligible cheques assigned to the same project bank account. Nothing was submitted.";
            return RedirectToAction(nameof(Index));
        }
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult CreateBankBatch(CreateChequeBankBatchViewModel viewModel)
    {
        if (ModelState.IsValid)
        {
            var result = _chequeManagerService.CreateBankBatch(viewModel);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Cheque bank submission batch created successfully.";
                return RedirectToAction(nameof(BankBatchDetails), new { id = result.BatchId });
            }
            if (result.Status == ChequeOperationStatus.NotFound) return NotFound();
            if (result.Status is ChequeOperationStatus.ConcurrencyConflict or ChequeOperationStatus.InvalidTransition)
            {
                TempData["ErrorMessage"] = result.Error;
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError(string.Empty, result.Error ?? "The batch could not be created.");
        }

        var current = _chequeManagerService.GetCreateBankBatch(
            viewModel.ChequeIds, viewModel.SubmissionDate ?? DateTime.Today);
        if (current == null) return RedirectToAction(nameof(Index));
        current.SubmissionDate = viewModel.SubmissionDate;
        current.Notes = viewModel.Notes;
        return View(current);
    }

    [HttpGet]
    public ActionResult BankBatches() => RedirectToAction("Index", "Payment", new { stage = "batches" });

    [HttpGet]
    public ActionResult BankBatchDetails(int id)
    {
        var model = _chequeManagerService.GetBankBatch(id);
        return model == null ? NotFound() : View(model);
    }

    [HttpGet]
    public ActionResult UpdateBankReceipt(int id)
    {
        var model = _chequeManagerService.GetBankReceipt(id);
        return model == null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult UpdateBankReceipt(ChequeBankBatchReceiptUpdateViewModel viewModel)
    {
        if (ModelState.IsValid)
        {
            var result = _chequeManagerService.UpdateBankReceipt(viewModel);
            if (result.Succeeded)
            {
                TempData["SuccessMessage"] = "Bank receipt details updated.";
                return RedirectToAction(nameof(BankBatchDetails), new { id = viewModel.Id });
            }
            if (result.Status == ChequeOperationStatus.NotFound) return NotFound();
            if (result.Status == ChequeOperationStatus.ConcurrencyConflict)
            {
                TempData["ErrorMessage"] = result.Error;
                return RedirectToAction(nameof(BankBatchDetails), new { id = viewModel.Id });
            }
            ModelState.AddModelError(string.Empty, result.Error ?? "The receipt details could not be updated.");
        }
        viewModel.HasExistingAttachment = _chequeManagerService.GetBankReceipt(viewModel.Id)
            ?.HasExistingAttachment ?? false;
        return View(viewModel);
    }

    [HttpGet]
    public ActionResult BankBatchReceipt(int id)
    {
        var model = _chequeManagerService.GetBankBatch(id);
        return model == null ? NotFound() : View(model);
    }

    [HttpGet]
    public ActionResult ExportBankBatchReceiptPdf(int id)
    {
        var bytes = _chequeManagerService.ExportBankBatchReceiptPdf(id);
        return bytes == null ? NotFound() : File(bytes, "application/pdf", $"cheque-bank-batch-{id}.pdf");
    }

    [HttpGet]
    public ActionResult BankReceiptAttachment(int id, bool download = false)
    {
        var storageKey = _chequeManagerService.GetBankReceiptAttachmentStorageKey(id);
        if (storageKey == null) return NotFound();
        var storedFile = _fileStorageService.OpenRead(storageKey);
        if (storedFile == null) return NotFound();
        if (!download) return File(storedFile.Stream, storedFile.ContentType);

        var extension = Path.GetExtension(storedFile.FileName);
        return File(storedFile.Stream, storedFile.ContentType, $"bank-receipt-batch-{id}{extension}");
    }

    [HttpGet]
    public ActionResult SettleReturned(int id)
    {
        var model = _chequeManagerService.GetSettleReturned(id, DateTime.Today);
        if (model == null)
        {
            var cheque = _chequeManagerService.Get(id);
            if (cheque == null) return NotFound();
            TempData["ErrorMessage"] = $"Cheque #{cheque.ChequeNo} is {cheque.Status} and cannot be settled from the returned workflow.";
            return RedirectToAction(nameof(Details), new { id });
        }
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult SettleReturned(SettleReturnedChequeViewModel viewModel)
    {
        if (!ModelState.IsValid)
        {
            var redisplay = ReloadSettleReturned(viewModel);
            return redisplay == null ? NotFound() : View(redisplay);
        }

        var result = _chequeManagerService.SettleReturned(viewModel);
        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = viewModel.Method switch
            {
                Models.Enums.ChequeSettlementMethod.BankTransfer => "Bank transfer settlement recorded and credited to the bank account.",
                Models.Enums.ChequeSettlementMethod.Cash => "Cash settlement recorded and credited to the cash/office account.",
                Models.Enums.ChequeSettlementMethod.ReplacementCheque => "Replacement cheque created and linked. Submit it to bank and record clearance to complete settlement.",
                Models.Enums.ChequeSettlementMethod.Redeposit => "Cheque re-deposited to the bank and deposit attempt count incremented.",
                _ => "Settlement recorded."
            };
            return RedirectToAction(nameof(Details), new { id = viewModel.ChequeId });
        }

        if (result.Status == ChequeOperationStatus.NotFound)
            return NotFound();

        if (result.Status is ChequeOperationStatus.InvalidTransition or ChequeOperationStatus.ConcurrencyConflict)
        {
            TempData["ErrorMessage"] = result.Error;
            return RedirectToAction(nameof(Details), new { id = viewModel.ChequeId });
        }

        ModelState.AddModelError(string.Empty, result.Error ?? "The settlement could not be saved.");
        var current = ReloadSettleReturned(viewModel);
        return current == null ? NotFound() : View(current);
    }

    [HttpGet]
    public ActionResult SettlementProofAttachment(int id, bool download = false)
    {
        var key = _chequeManagerService.GetSettlementProofAttachmentStorageKey(id);
        if (key == null) return NotFound();
        var file = _fileStorageService.OpenRead(key);
        if (file == null) return NotFound();
        return download
            ? File(file.Stream, file.ContentType, $"cheque-settlement-{id}-proof{Path.GetExtension(file.FileName)}")
            : File(file.Stream, file.ContentType);
    }

    private SettleReturnedChequeViewModel? ReloadSettleReturned(SettleReturnedChequeViewModel submitted)
    {
        var current = _chequeManagerService.GetSettleReturned(submitted.ChequeId, DateTime.Today);
        if (current == null) return null;
        current.Method = submitted.Method;
        current.Amount = submitted.Amount;
        current.PaymentDate = submitted.PaymentDate ?? current.PaymentDate;
        current.TargetBankAccountId = submitted.TargetBankAccountId;
        current.TransferReference = submitted.TransferReference;
        current.ReceiptNumber = submitted.ReceiptNumber;
        current.ReplacementChequeNo = submitted.ReplacementChequeNo;
        current.ReplacementBankName = submitted.ReplacementBankName;
        current.ReplacementDueDate = submitted.ReplacementDueDate ?? current.ReplacementDueDate;
        current.Notes = submitted.Notes;
        return current;
    }

    [HttpGet]
    public ActionResult ProofAttachment(int id, ChequeWorkflowOperation operation, bool download = false)
    {
        var key = _chequeManagerService.GetProofAttachmentStorageKey(id, operation);
        if (key == null) return NotFound();
        var file = _fileStorageService.OpenRead(key);
        if (file == null) return NotFound();
        return download
            ? File(file.Stream, file.ContentType, $"cheque-{id}-{operation}-proof{Path.GetExtension(file.FileName)}")
            : File(file.Stream, file.ContentType);
    }

    private ActionResult WorkflowView(
        int id,
        ChequeWorkflowOperation operation,
        string viewName)
    {
        var model = _chequeManagerService.GetWorkflow(id, operation, DateTime.Today);
        return model == null ? NotFound() : View(viewName, model);
    }

    private ActionResult ProcessWorkflow(
        ChequeWorkflowViewModel viewModel,
        ChequeWorkflowOperation operation,
        Func<ChequeWorkflowViewModel, ChequeOperationResult> operationHandler,
        string viewName,
        string successMessage)
    {
        viewModel.Operation = operation;
        if (!ModelState.IsValid)
            return RedisplayWorkflow(viewModel, operation, viewName);

        var result = operationHandler(viewModel);
        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = successMessage;
            if (result.NotificationWarning != null) TempData["ErrorMessage"] = result.NotificationWarning;
            return RedirectToAction("Index", "Payment");
        }
        if (result.Status == ChequeOperationStatus.NotFound)
            return NotFound();
        if (result.Status == ChequeOperationStatus.InvalidTransition)
        {
            TempData["ErrorMessage"] = result.Error;
            return RedirectToAction("Index", "Payment");
        }
        if (result.Status == ChequeOperationStatus.ConcurrencyConflict)
        {
            TempData["ErrorMessage"] = result.Error;
            return RedirectToAction("Index", "Payment");
        }

        ModelState.AddModelError(string.Empty, result.Error ?? "The cheque could not be updated.");
        return RedisplayWorkflow(viewModel, operation, viewName);
    }

    private ActionResult RedisplayWorkflow(
        ChequeWorkflowViewModel submitted,
        ChequeWorkflowOperation operation,
        string viewName)
    {
        var current = _chequeManagerService.GetWorkflow(submitted.Id, operation, DateTime.Today);
        if (current == null) return NotFound();

        submitted.ChequeNo = current.ChequeNo;
        submitted.Amount = current.Amount;
        submitted.CurrentStatus = current.CurrentStatus;
        submitted.Version = current.Version;
        submitted.LinkedPaymentVersion = current.LinkedPaymentVersion;
        submitted.BankAccountVersion = current.BankAccountVersion;
        submitted.BankAccountId = current.BankAccountId;
        submitted.BankAccountName = current.BankAccountName;
        submitted.BankAccounts = current.BankAccounts;
        submitted.DepositAttemptCount = current.DepositAttemptCount;
        return View(viewName, submitted);
    }
}
