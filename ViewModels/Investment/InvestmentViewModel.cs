using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.Installment;
using HossamFullAuth.ViewModels.Owner;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HossamFullAuth.ViewModels.Investment
{
    public class ViewInvestmentViewModel
    {
        public int Id { get; set; }
        //
        [Display(Name = "Name")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Name { get; set; } = string.Empty;
        //
        [Display(Name = "Owner")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public int OwnerId { get; set; }
        //
        [Display(Name = "Owner")]
        public ViewOwnerViewModel? Owner { get; set; }
        //
        [Display(Name = "Bank Account")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public int BankAccountsId { get; set; }
        //
        [Display(Name = "Bank Account")]
        public ViewAccountViewModel? BankAccounts { get; set; }

        [ValidateNever]
        public IReadOnlyList<ViewOwnerViewModel> OwnerOptions { get; set; } = [];

        [ValidateNever]
        public IReadOnlyList<ViewAccountViewModel> BankAccountOptions { get; set; } = [];
        //
        [Display(Name = "Amount")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        public decimal Amount { get; set; }
        //
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "No Of Installments")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        public int NoOfInstallments { get; set; }
        //
        [Display(Name = "Installments")]
        public ICollection<ViewInstallmentViewModel> Installments { get; set; }
        //
        public ViewInvestmentViewModel()
        {
            // ReSharper disable once VirtualMemberCallInConstructor
            Installments = new HashSet<ViewInstallmentViewModel>();
        }
    }

    public class CreateInvestmentViewModel : ViewInvestmentViewModel
    {
    }

    public class EditInvestmentViewModel : ViewInvestmentViewModel
    {
    }
}
