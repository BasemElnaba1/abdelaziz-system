using System;
using System.ComponentModel.DataAnnotations;
using System.Web;

namespace HossamFullAuth.ViewModels.Transfer
{
    public class ViewTransferViewModel
    {
        public int Id { get; set; }
        //
        [Display(Name = "Amount")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        public decimal Amount { get; set; }
        //
        [Display(Name = "Transfer Approval Attachment")]
        public string? TransferApprovalAtt { get; set; }
        //
        [Display(Name = "Transfer Approval Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public HttpPostedFileBase? TransferApprovalAttachment { get; set; }
        //
        [Display(Name = "Date of Collect")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime? DateOfCollect { get; set; }
        //
        [Display(Name = "Bank State Attachment")]
        public string? BankStateAtt { get; set; }
        //
        [Display(Name = "Bank State Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public HttpPostedFileBase? BankStateAttachment { get; set; }
    }
}
