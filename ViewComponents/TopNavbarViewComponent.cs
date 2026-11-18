using HossamFullAuth.Models;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Services.Tenant;
using HossamFullAuth.ViewModels.UI;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace HossamFullAuth.ViewComponents;

public sealed class TopNavbarViewComponent(
    ICurrentUser currentUser,
    UserManager<Users> userManager,
    ITenantIdentityLinkService tenantIdentityLinkService,
    HossamFullAuth.Services.Supplier.SupplierPortalService supplierPortal, HossamFullAuth.Data.AppDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(TopNavbarModel navigation)
    {
        var displayName = currentUser.UserName ?? "User";
        Users? user = null;

        if (currentUser.IsAuthenticated && !string.IsNullOrWhiteSpace(currentUser.UserId))
        {
            user = await userManager.FindByIdAsync(currentUser.UserId);
            if (user != null)
            {
                displayName = string.IsNullOrWhiteSpace(user.FullName)
                    ? user.UserName ?? displayName
                    : user.FullName;
            }
        }

        var userMenu = new UserMenuModel
        {
            DisplayName = displayName,
            MenuItems =
            [
                new NavLinkItem
                {
                    Label = "Reset Password",
                    Controller = "Account",
                    Action = "ChangePassword",
                },
            ],
        };

        var accountEmail = currentUser.IsAuthenticated
            ? user?.Email ?? user?.UserName ?? currentUser.UserName
            : null;
        var pendingTenantAccounts = currentUser.IsInRole(ApplicationRoles.Admin)
                                    || currentUser.IsInRole(ApplicationRoles.Employee)
            ? await tenantIdentityLinkService.GetPendingAccountNotificationsAsync(
                cancellationToken: HttpContext.RequestAborted)
            : null;

        if (currentUser.IsInRole(ApplicationRoles.Admin) || currentUser.IsInRole(ApplicationRoles.Employee))
        {
            ViewData["UnassignedMaintenanceCount"] = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.Requests.Where(r => !r.IsDeleted && r.State == HossamFullAuth.Models.Enums.StateOfRequest.Unassigned), HttpContext.RequestAborted);
            var accounts = await supplierPortal.AccountsAsync();
            ViewData["PendingSupplierCount"] = accounts?.Accounts.Count(a => a.Status == "Pending") ?? 0;
        }

        return View(
            "~/Views/Shared/Components/Navigation/_TopNavbar.cshtml",
            new TopNavbarRenderModel(
                navigation,
                currentUser.IsAuthenticated,
                userMenu,
                accountEmail,
                pendingTenantAccounts));
    }
}
