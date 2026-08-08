using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Owner;
using HossamFullAuth.ViewModels.Unit;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Account;

namespace HossamFullAuth.ViewModels.Project
{
    public class ViewProjectViewModel
    {
        public int Id { get; set; }
        //
        [Display(Name = "Name")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Name { get; set; }
        //
        [Display(Name = "Address")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Address { get; set; }
        //
        [Display(Name = "Emirate")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public Emirate Emirates { get; set; }
        //
        [Display(Name = "PRP No")]
        // ReSharper disable once InconsistentNaming
        public string PRPNo { get; set; }
        //
        [Display(Name = "Plot No")]
        public string PlotNo { get; set; }
        [Display(Name = "Land No")]
        public string LandNo { get; set; }
        //
        [Display(Name = "Elect And Water Account")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string ElectricityAndWaterAcoount { get; set; }
        //
        [Display(Name = "Type Of Project")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public TypeOfProject TypeOfProject { get; set; }
        //
        [Display(Name = "No Of Units")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        public int NoofUnits { get; set; }
        //
        [Display(Name = "Units")]
        public ICollection<ViewUnitViewModel> Units { get; set; }
        //
        [Display(Name = "Owner")]
        public int OwnerId { get; set; }
        //
        [Display(Name = "Owner")]
        public ViewOwnerViewModel Owner { get; set; }
        //
        [Display(Name = "Units Count")]
        public int UnitsCount { get; set; } = 0;
        //
        [Display(Name = "Bank Account")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public int BankAccountId { get; set; }
        //
        [Display(Name = "Bank Account")]
        public ViewAccountViewModel BankAccount { get; set; }
    }
}