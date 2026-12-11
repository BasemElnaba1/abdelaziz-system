using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HossamFullAuth.ViewModels.Account
{
    public class ViewAccountViewModel
    {
        public int Id { get; set; }

        public Guid Version { get; set; }

        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Account Value")]
        public decimal AccountValue { get; set; }
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Account Name")]
        public string AccountName { get; set; } = string.Empty;

        [Display(Name = "Account Type")]
        public HossamFullAuth.Models.Enums.PropertyAccountType AccountType { get; set; } = HossamFullAuth.Models.Enums.PropertyAccountType.Bank;

        [Display(Name = "Bank Name")]
        [StringLength(150)]
        public string? BankName { get; set; }

        [Display(Name = "Account Number / IBAN")]
        [StringLength(100)]
        public string? AccountNumberOrIban { get; set; }

        [Display(Name = "Branch")]
        [StringLength(150)]
        public string? Branch { get; set; }

        public bool Selected { get; set; }
    }

    public class CreateBankAccountViewModel : ViewAccountViewModel
    {
        public int? ProjectId { get; set; }

        [ValidateNever]
        public bool Modal { get; set; }

        [ValidateNever]
        public string ProjectName { get; set; } = string.Empty;
    }

    public class EditBankAccountViewModel : ViewAccountViewModel
    {
        public int? ProjectId { get; set; }

        [ValidateNever]
        public string ProjectName { get; set; } = string.Empty;
    }

}
