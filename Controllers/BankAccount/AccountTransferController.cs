using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.ViewModels.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.Controllers.BankAccount;

[Authorize(Roles = RoleName.All)]
public sealed class AccountTransferController(IAccountTransferService accountTransferService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        int? projectId,
        int? accountId,
        AccountTransferStatus? status,
        CancellationToken cancellationToken)
    {
        var model = await accountTransferService.GetWorkspaceAsync(
            projectId, accountId, status, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        CreateAccountTransferInput input,
        CancellationToken cancellationToken)
    {
        var result = await accountTransferService.CreateTransferAsync(input, cancellationToken);
        if (result.Succeeded)
            TempData["TransferSuccess"] = $"Internal cash transfer #{result.TransferId} posted successfully.";
        else
            TempData["TransferError"] = result.Error ?? "Could not complete the internal transfer.";

        return RedirectToAction(nameof(Index), new { projectId = input.ProjectId });
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.AdministratorsAndEmployees)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reverse(
        int transferId,
        string reason,
        int? returnProjectId,
        CancellationToken cancellationToken)
    {
        var result = await accountTransferService.ReverseTransferAsync(transferId, reason, cancellationToken);
        if (result.Succeeded)
            TempData["TransferSuccess"] = $"Transfer #{transferId} was reversed and account balances were restored.";
        else
            TempData["TransferError"] = result.Error ?? "Could not reverse the transfer.";

        return RedirectToAction(nameof(Index), new { projectId = returnProjectId });
    }
}
