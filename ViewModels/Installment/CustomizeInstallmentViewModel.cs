using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.ViewModels.Installment
{
    public class CustomizeInstallmentViewModel
    {
        public int InstallmentId { get; set; }
        public int InvestmentId { get; set; }
        public int OwnerId { get; set; }
        //
        [Display(Name = "Installment Amount")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        public decimal InstallmentAmount { get; set; }
        //
        [DataType(DataType.Date, ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "DateValidation")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
        [Display(Name = "Date")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public DateTime Date { get; set; }

        public string DateStr => Date.ToString("yyyy-MM-dd");
        //
        [Display(Name = "State")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public InstallmentState State { get; set; }

        public string StateStr => State.ToString();
        //
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Investment Account Name")]
        public string InvestmentAccountName { get; set; }
        public int InvestmentBankAccountsId { get; set; }
        //
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Installment Account Name")]
        public string InstallmentAccountName { get; set; }
        public int InstallmentBankAccountsId { get; set; }
        //
        [Display(Name = "Investment Name")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string InvestmentName { get; set; }
        //
        [Display(Name = "Owner Name")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string OwnerName { get; set; }
        //
    }
}