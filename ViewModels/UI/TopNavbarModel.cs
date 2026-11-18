using HossamFullAuth.ViewModels.UI;

namespace HossamFullAuth.ViewModels.UI;

/// <summary>
/// Data contract for the reusable top navigation bar.
/// </summary>
public sealed class TopNavbarModel
{
    public const string BrandName = "RealState";

    public string BrandTitle { get; init; } = BrandName;

    public string? BrandSubtitle { get; init; }

    /// <summary>Inline SVG markup for the brand mark.</summary>
    public string? BrandIcon { get; init; }

    public string BrandController { get; init; } = "Home";

    public string BrandAction { get; init; } = "Index";

    public IReadOnlyList<NavLinkItem> NavItems { get; init; } = [];

    /// <summary>Renders the search panel toggle in the right-hand controls.</summary>
    public bool ShowSearch { get; init; }

    /// <summary>Renders the notifications toggle in the right-hand controls.</summary>
    public bool ShowNotifications { get; init; }

    /// <summary>Renders the signed-in user menu / sign-in button.</summary>
    public bool ShowUserMenu { get; init; } = true;
}
