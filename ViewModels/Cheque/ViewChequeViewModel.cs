using System;
using System.ComponentModel.DataAnnotations;
using System.Web;

namespace HossamFullAuth.ViewModels.Cheque
{
    public class ViewChequeViewModel
    {
        public int Id { get; set; }

        //
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Bank Name")]
        public string BankName { get; set; } = string.Empty;

        //
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Cheque No")]
        public string ChequeNo { get; set; } = string.Empty;

        //
        [DataType(DataType.Date)]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Received Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime ReceivedDate { get; set; }

        //
        [Display(Name = "Date Cash Inside Account")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime? DateInsideAccount { get; set; }

        //
        [Display(Name = "Date of Collect")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime? DateOfCollect { get; set; }

        //
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation",
            ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Amount")]
        public decimal Amount { get; set; }

        //
        [Display(Name = "Cheque State")]
        public bool ChequeStateValid => ReceivedDate.AddMonths(6) >= DateTime.Now;

        //
        [Display(Name = "Copy Attachment")] public string? CopyAtt { get; set; }

        //
        [Display(Name = "Date Of Collect Attachment")]
        public string? DateOfCollectAtt { get; set; }

        //
        [Display(Name = "Bank State Attachment")]
        public string? BankStateAtt { get; set; }

        //
        [Display(Name = "Copy Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public HttpPostedFileBase? CopyAttachment { get; set; }

        //
        [Display(Name = "Date Of Collect Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public HttpPostedFileBase? DateOfCollectAttachment { get; set; }

        //
        [Display(Name = "Bank State Attachment")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public HttpPostedFileBase? BankStateAttachment { get; set; }
    }
}
