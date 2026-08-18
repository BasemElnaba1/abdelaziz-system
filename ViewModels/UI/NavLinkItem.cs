namespace HossamFullAuth.ViewModels.UI;

/// <summary>
/// A single entry in a navigation menu. Optional children render a dropdown group.
/// </summary>
public sealed class NavLinkItem
{
    public string Label { get; init; } = string.Empty;

    public string? Controller { get; init; }

    public string? Action { get; init; }

    /// <summary>Optional in-page destination appended to the generated URL.</summary>
    public string? Fragment { get; init; }

    /// <summary>Inline SVG markup to render before the label.</summary>
    public string? Icon { get; init; }

    /// <summary>Overrides active-state detection for the current request.</summary>
    public bool? IsActive { get; init; }

    /// <summary>Short text rendered as a trailing badge (e.g. a count).</summary>
    public string? Badge { get; init; }

    /// <summary>When set, the item is rendered as a dropdown group with these children.</summary>
    public IReadOnlyList<NavLinkItem>? Children { get; init; }

    public bool IsSectionHeader { get; init; }

    /// <summary>Stretches the link to full width (used inside vertical mobile menus).</summary>
    public bool FullWidth { get; init; }
}
