using HossamFullAuth.ViewModels.Project;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.TaxSetting;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HossamFullAuth.ViewModels.Owner
{
    public class ViewOwnerViewModel
    {
        public int Id { get; set; }
        //
        [Display(Name = "Name")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Name { get; set; }
        //
        [Display(Name = "Office Number")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string OfficeNumber { get; set; }
        //
        [Display(Name = "Address")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Address { get; set; }
        //
        [Display(Name = "Phone")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        //[Phone(ErrorMessageResourceType =typeof(Localization.Shared.Resource),ErrorMessageResourceName = "PhoneValidation")]
        //[DataType(DataType.PhoneNumber, ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "PhoneValidation")]
        public string PhoneNumber { get; set; }
        //
        [Display(Name = "Trn No.")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string TrnNo { get; set; }
        //
        [Display(Name = "Portal Email")]
        [EmailAddress(ErrorMessage = "Enter a valid portal email address.")]
        public string? PortalEmail { get; set; }
        //
        [Display(Name = "Enable Portal Access")]
        public bool EnablePortalAccess { get; set; }
        //
        [ValidateNever]
        public string? ApplicationUserId { get; set; }
        //
        [ValidateNever]
        public bool PortalActivationPending { get; set; }
        //
        public List<ProjectOwnershipViewModel> ProjectOwnerships { get; set; } = new();
        //
        [ValidateNever]
        public IReadOnlyList<ProjectOwnershipOptionViewModel> ProjectOptions { get; set; } = [];
        //
        [Display(Name = "Project Count")]
        [ValidateNever]
        public ICollection<ViewProjectViewModel> Projects { get; set; } = new List<ViewProjectViewModel>();
        [ValidateNever]
        public ICollection<ViewTaxSettingViewModel> Taxes { get; set; } = new List<ViewTaxSettingViewModel>();
        //
        public int ProjectsCount { get; set; }
        [ValidateNever]
        public int UnitCapacity { get; set; }
        [ValidateNever]
        public int ConfiguredUnits { get; set; }
    }

    public sealed record OwnerIndexViewModel(
        IReadOnlyList<ViewOwnerViewModel> Owners,
        IReadOnlyList<string> Locations,
        OwnerPortfolioSummaryViewModel Summary);

    public sealed record OwnerPortfolioSummaryViewModel(
        int TotalOwners,
        int TotalProperties,
        int TotalUnitCapacity,
        int ConfiguredUnits);
}
