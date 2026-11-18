using HossamFullAuth.ViewModels.Tenant;

namespace HossamFullAuth.ViewModels.UI;

public sealed record TopNavbarRenderModel(
    TopNavbarModel Navigation,
    bool IsSignedIn,
    UserMenuModel UserMenu,
    string? AccountEmail = null,
    PendingTenantAccountNotificationsViewModel? PendingTenantAccounts = null);
