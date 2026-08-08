using System;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Owner;

namespace HossamFullAuth.ViewModels.TaxSetting
{
    public class ViewTaxSettingViewModel
    {
        public int Id { get; set; }
        public int OwnerId { get; set; }

        [Display(Name = "Owner")]
        public ViewOwnerViewModel Owner { get; set; }

        [Display(Name = "To Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        [DataType(DataType.Date)]
        public DateTime To { get; set; }
        //
        [Display(Name = "From Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        [DataType(DataType.Date)]
        public DateTime From { get; set; }
    }


    public class CreateTaxSettingViewModel : ViewTaxSettingViewModel
    {
    }

    public class EditTaxSettingViewModel : ViewTaxSettingViewModel
    {
    }
}
