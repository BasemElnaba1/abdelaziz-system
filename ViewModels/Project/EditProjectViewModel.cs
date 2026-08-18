using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HossamFullAuth.ViewModels.Project
{
    public class EditProjectViewModel:ViewProjectViewModel
    {
    }

    public sealed class ProjectOwnerEditViewModel
    {
        public int? OwnerId { get; set; }

        [Range(typeof(decimal), "0.01", "100",
            ErrorMessage = "Ownership percentage must be greater than 0 and no more than 100.")]
        public decimal? OwnershipPercentage { get; set; }

        [ValidateNever]
        public string OwnerName { get; set; } = string.Empty;

        [ValidateNever]
        public bool IsExisting { get; set; }
    }

    public sealed class ProjectOwnerOptionViewModel
    {
        public int OwnerId { get; init; }
        public string Name { get; init; } = string.Empty;
    }
}
