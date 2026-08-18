using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HossamFullAuth.ViewModels.Owner;

public sealed class ProjectOwnershipViewModel
{
    public int? ProjectId { get; set; }

    [Range(typeof(decimal), "0.01", "100",
        ErrorMessage = "Ownership percentage must be greater than 0 and no more than 100.")]
    public decimal? OwnershipPercentage { get; set; }

    [ValidateNever]
    public string ProjectName { get; set; } = string.Empty;

    [ValidateNever]
    public string ProjectReference { get; set; } = string.Empty;

    [ValidateNever]
    public string Address { get; set; } = string.Empty;

    [ValidateNever]
    public Emirate Location { get; set; }

    [ValidateNever]
    public int UnitCapacity { get; set; }

    [ValidateNever]
    public int ConfiguredUnits { get; set; }
}

public sealed class ProjectOwnershipOptionViewModel
{
    public int ProjectId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public string Location { get; init; } = string.Empty;
    public decimal AssignedToOtherOwners { get; init; }
    public decimal AvailablePercentage => Math.Max(0, 100 - AssignedToOtherOwners);
}
