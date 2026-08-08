using System;
using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.ChequeWithOutDate
{
    public class ViewChequeWithOutDateViewModel
    {
        public int Id { get; set; }
        //
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Amount")]
        public decimal Amount { get; set; }
        //
        [Display(Name = "Date Cash Inside Account")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime? DateInsideAccount { get; set; }
    }
}