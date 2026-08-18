using System;
using System.ComponentModel.DataAnnotations;
using System.Web;

namespace HossamFullAuth.ViewModels.Cash
{
    public class ViewCashViewModel
    {
        public int Id { get; set; }
        //
        [Display(Name = "Received Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [DataType(DataType.Date)]
        public DateTime ReceivedDate { get; set; }
        //
        [Display(Name = "Date Add Cash Inside Account")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [DataType(DataType.Date)]
        public DateTime? DateInsideAccount { get; set; }
        //
        [Range(minimum: 1,maximum: double.MaxValue,ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Amount")]
        public decimal Amount { get; set; }
        //
        [Display(Name = "Bank State Attachment")]
        public string? BankState { get; set; }
        //
        [Display(Name = "Bank State Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public HttpPostedFileBase? BankStateAtt { get; set; }
        //
        [Display(Name = "Deposit receipt Attachment")]
        public string? DepositRec { get; set; }
        //
        [Display(Name = "Bank State Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public HttpPostedFileBase? DepositRecAtt { get; set; }
    }
}
