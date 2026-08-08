using HossamFullAuth.ViewModels.Project;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.TaxSetting;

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
        [Display(Name = "Project Count")]
        public  ICollection<ViewProjectViewModel> Projects { get; set; }
        public  ICollection<ViewTaxSettingViewModel> Taxes { get; set; }
        //
        public int ProjectsCount { get; set; }
    }
}