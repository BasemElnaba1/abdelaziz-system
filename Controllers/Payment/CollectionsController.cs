using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.ViewModels.Payment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.Payment;

[Authorize(Roles = RoleName.All)]
public sealed class CollectionsController(ICollectionsService collectionsService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        int? projectId,
        ScheduledInstallmentStatus? status,
        CancellationToken cancellationToken)
    {
        var model = await collectionsService.GetInstallmentsIndexAsync(projectId, status, cancellationToken);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Contract(int id, CancellationToken cancellationToken)
    {
        var items = await collectionsService.GetContractInstallmentsAsync(id, cancellationToken);
        ViewBag.ContractId = id;
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Installment(int id, CancellationToken cancellationToken)
    {
        var model = await collectionsService.GetInstallmentDetailsAsync(id, cancellationToken);
        if (model == null)
            return NotFound();
        return View(model);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordTransaction(
        RecordInstallmentTransactionInput input,
        CancellationToken cancellationToken)
    {
        var result = await collectionsService.RecordTransactionAsync(input, cancellationToken);
        if (!result.Succeeded)
            TempData["CollectionsError"] = result.Error;
        else
            TempData["CollectionsSuccess"] = string.IsNullOrWhiteSpace(result.ReceiptNumber)
                ? "Payment instrument recorded."
                : $"Payment recorded. Receipt: {result.ReceiptNumber}";

        return RedirectToAction(nameof(Installment), new { id = input.ScheduledInstallmentId });
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearCheque(
        int installmentId,
        int transactionId,
        int propertyBankAccountId,
        DateTime clearedDate,
        CancellationToken cancellationToken)
    {
        var result = await collectionsService.ClearChequeTransactionAsync(
            transactionId, propertyBankAccountId, clearedDate, cancellationToken);
        if (!result.Succeeded)
            TempData["CollectionsError"] = result.Error;
        else
            TempData["CollectionsSuccess"] = $"Cheque cleared. Receipt: {result.ReceiptNumber}";

        return RedirectToAction(nameof(Installment), new { id = installmentId });
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReplaceCheque(
        ReplaceChequeTransactionInput input,
        CancellationToken cancellationToken)
    {
        var result = await collectionsService.ReplaceChequeTransactionAsync(input, cancellationToken);
        if (!result.Succeeded)
            TempData["CollectionsError"] = result.Error;
        else
            TempData["CollectionsSuccess"] = $"Cheque replaced & archived. Receipt: {result.ReceiptNumber}";

        return RedirectToAction(nameof(Installment), new { id = input.ScheduledInstallmentId });
    }
}
