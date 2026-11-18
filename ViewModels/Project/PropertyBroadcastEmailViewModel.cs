using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HossamFullAuth.ViewModels.Project;

public sealed class PropertyBroadcastEmailViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Select a property.")]
    public int PropertyId { get; set; }

    [Required, StringLength(200)]
    public string Subject { get; set; } = "Building Maintenance Notice";

    [Required, StringLength(10000)]
    public string Message { get; set; } =
        "Dear {TenantName},\n\n" +
        "Please be informed that maintenance work will take place at {PropertyName}.\n" +
        "This may temporarily affect some building services.\n\n" +
        "Please contact management if you need assistance.\n\n" +
        "Best regards,\n" +
        "Real Estate Management";

    [ValidateNever]
    public string PropertyName { get; set; } = string.Empty;

    [ValidateNever]
    public int SkippedCount { get; set; }

    [ValidateNever]
    public IReadOnlyList<ViewProjectViewModel> PropertyOptions { get; set; } = [];

    [ValidateNever]
    public IReadOnlyList<PropertyBroadcastRecipientViewModel> Recipients { get; set; } = [];
}

public sealed record PropertyBroadcastRecipientViewModel(
    string TenantName,
    string Email,
    string UnitNumber);
