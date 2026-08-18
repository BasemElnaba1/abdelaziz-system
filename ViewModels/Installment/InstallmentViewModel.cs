using HossamFullAuth.Models.Enums;
using System;
using System.ComponentModel.DataAnnotations;
using System.Web;
using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.Investment;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;


namespace HossamFullAuth.ViewModels.Installment
{
    public class ViewInstallmentViewModel
    {
        public int Id { get; set; }
        //
        [Display(Name = "Investment")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public int InvestmentId { get; set; }
        //
        [Display(Name = "Investment")]
        public ViewInvestmentViewModel? Investment { get; set; }
        //
        [Display(Name = "Amount")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        public decimal Amount { get; set; }
        //
        [DataType(DataType.Date, ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "DateValidation")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
        [Display(Name = "Date")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public DateTime Date { get; set; }
        //
        [Display(Name = "State")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public InstallmentState State { get; set; }
        //
        [Display(Name = "Bank Account")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public int BankAccountsId { get; set; }
        //
        [Display(Name = "Bank Account")]
        public ViewAccountViewModel? BankAccounts { get; set; }

        [ValidateNever]
        public IReadOnlyList<ViewAccountViewModel> BankAccountOptions { get; set; } = [];
        //
        [Display(Name = "Check Attachment")]
        public string? CheckAttachment { get; set; }
        //
        [Display(Name = "Receipt Attachment")]
        public string? ReceiptAttachment { get; set; }
        //
        [Display(Name = "Check Attachment")]
        public HttpPostedFileBase? CheckAtt { get; set; }
        //
        [Display(Name = "Receipt Attachment")]
        public HttpPostedFileBase? ReceiptAtt { get; set; }
    }

    public class CreateInstallmentViewModel: ViewInstallmentViewModel
    {
    }
    public class EditInstallmentViewModel : ViewInstallmentViewModel
    {
    }
}
