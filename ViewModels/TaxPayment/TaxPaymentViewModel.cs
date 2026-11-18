using System;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Owner;
using System.Web;

namespace HossamFullAuth.ViewModels.TaxPayment
{
    public class ViewTaxPaymentViewModel
    {
        public int Id { get; set; }
        [Display(Name = "Owner")]

        public int OwnerId { get; set; }
        [Display(Name = "Owner")]

        public ViewOwnerViewModel Owner { get; set; }
        [Display(Name = "Payment Form Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [DataType(DataType.Date)] public DateTime PaymentFormDate { get; set; }
        [Display(Name = "Payment To Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [DataType(DataType.Date)] public DateTime PaymentToDate { get; set; }
        [Display(Name = "Is Pay")]

        public bool IsPay { get; set; } = false;
        [Display(Name = "Pay Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [DataType(DataType.Date)]
        public DateTime? IsPayDate { get; set; }
        [Display(Name = "Amount")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public decimal Amount { get; set; }
        [Display(Name = "Tax Attachment")]
        public string? TaxAtt { get; set; }
        [Display(Name = "Tax Attachment")]
        public HttpPostedFileBase? TaxAttachment { get; set; }
    }

    public class CreateTaxPaymentViewModel : ViewTaxPaymentViewModel
    {
    }

    public class EditTaxPaymentViewModel : ViewTaxPaymentViewModel
    {
    }
}
