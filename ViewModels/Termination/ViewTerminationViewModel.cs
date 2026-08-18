using HossamFullAuth.ViewModels.Contract;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Web;
using HossamFullAuth.ViewModels.Refunds;

namespace HossamFullAuth.ViewModels.Termination
{
    public class ViewTerminationViewModel
    {
        public int Id { get; set; }

        //
        [Display(Name = "Tawtheeq Attachment")]
        public string? Tawtheeq { get; set; }

        //
        [Display(Name = "Tawtheeq Attachment")]
        public HttpPostedFileBase? TawtheeqAttachment { get; set; }

        //
        [Display(Name = "Letter Attachment")] public string? Letter { get; set; }

        //
        [Display(Name = "Letter Attachment")] public HttpPostedFileBase? LetterAttachment { get; set; }

        //
        [Display(Name = "ADDC Attachment")]
        // ReSharper disable once IdentifierTypo
        // ReSharper disable once InconsistentNaming
        public string? ADDC { get; set; }

        //
        [Display(Name = "ADDC Attachment")]
        // ReSharper disable once IdentifierTypo
        // ReSharper disable once InconsistentNaming
        public HttpPostedFileBase? ADDCAttachment { get; set; }

        //
        [Display(Name = "Payment Approval Attachment")]
        public string? PaymentApproval { get; set; }

        //
        [Display(Name = "Payment Approval Attachment")]
        public HttpPostedFileBase? PaymentApprovalAttachment { get; set; }

        //
        [Display(Name = "Termination Details")]
        public string? TerminationDetails { get; set; }

        //
        [Display(Name = "Termination Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [DataType(DataType.Date, ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "DateValidation")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public DateTime Date { get; set; }

        //
        [Display(Name = "Contract")] public int ContractId { get; set; }

        //
        [Display(Name = "Contract")] public ViewContractViewModel? Contract { get; set; }
        [Display(Name = "Refunds")] public ICollection<ViewRefundsViewModel> Refunds { get; set; }

        public ViewTerminationViewModel()
        {
            Refunds = new HashSet<ViewRefundsViewModel>();
        }
    }
}
