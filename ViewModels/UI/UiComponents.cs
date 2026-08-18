namespace HossamFullAuth.ViewModels.UI;

/// <summary>Parameters for <c>Components/UI/_Button</c>.</summary>
public sealed record ButtonModel(
    string? Text = null,
    string Variant = "primary",
    string Size = "md",
    string Type = "button",
    string? Icon = null,
    string? Href = null,
    string? Controller = null,
    string? Action = null,
    bool Disabled = false,
    string? Class = null);

/// <summary>Parameters for <c>Components/UI/_Input</c>.</summary>
public sealed record InputModel(
    string? Name = null,
    string? Id = null,
    string? Label = null,
    string Type = "text",
    string? Value = null,
    string? Placeholder = null,
    string? Hint = null,
    string? Error = null,
    bool Required = false,
    bool Disabled = false,
    bool Autofocus = false);

/// <summary>Parameters for <c>Components/UI/_Card</c>. Content fields accept inline HTML.</summary>
public sealed record CardModel(
    string? Title = null,
    string? Subtitle = null,
    string Content = "",
    string? Footer = null,
    string? HeaderActions = null,
    string? Class = null);

/// <summary>Parameters for <c>Components/UI/_Badge</c>.</summary>
public sealed record BadgeModel(
    string Text = "",
    string Variant = "blue",
    string? Icon = null,
    string? Class = null);

/// <summary>Parameters for <c>Components/UI/_Modal</c>. Content fields accept inline HTML.</summary>
public sealed record ModalModel(
    string Id = "modal",
    string? Title = null,
    string Content = "",
    string? Footer = null,
    string Size = "md",
    bool Open = false);

/// <summary>Parameters for <c>Components/UI/_Dropdown</c>. Content accepts inline HTML.</summary>
public sealed record DropdownModel(
    string Id = "dropdown",
    string Label = "Menu",
    string? Icon = null,
    string Content = "",
    string? Width = null,
    string Variant = "outline");

/// <summary>Parameters for <c>Components/UI/_Container</c>. Content accepts inline HTML.</summary>
public sealed record ContainerModel(string Content = "", bool Narrow = false, string? Class = null);

/// <summary>Parameters for <c>Components/Feedback/_Alert</c>.</summary>
public sealed record AlertModel(
    string Variant = "info",
    string? Title = null,
    string Message = "",
    bool Dismissible = false);

/// <summary>Parameters for <c>Components/Feedback/_Toast</c>.</summary>
public sealed record ToastModel(string Title = "", string? Message = null, string Variant = "info", bool AutoDismiss = false);

/// <summary>Parameters for <c>Components/Feedback/_Spinner</c>.</summary>
public sealed record SpinnerModel(string Size = "md", string? Label = null);

/// <summary>Parameters for <c>Components/Feedback/_EmptyState</c>.</summary>
public sealed record EmptyStateModel(string Title = "", string? Description = null, string? Icon = null, string? Action = null, string? Class = null);

/// <summary>Parameters for <c>Components/Layout/_Footer</c>.</summary>
public sealed record FooterModel(string? Brand = null, int? Year = null, bool ShowPrivacy = true);
