using HossamFullAuth.ViewModels.UI;

namespace HossamFullAuth.ViewModels.UI;

/// <summary>
/// Data contract for the user menu shown in the top navigation bar.
/// </summary>
public sealed class UserMenuModel
{
    public string DisplayName { get; init; } = string.Empty;

    public string? Subtitle { get; init; }

    public IReadOnlyList<NavLinkItem> MenuItems { get; init; } = [];

    /// <summary>Renders the sign-out form posting to the given route.</summary>
    public bool ShowSignOut { get; init; } = true;

    public string SignOutController { get; init; } = "Account";

    public string SignOutAction { get; init; } = "Logout";
}
