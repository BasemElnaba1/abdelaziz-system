using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;
using HossamFullAuth.ViewModels.Owner;

namespace HossamFullAuth.ViewModels.Account
{
    public class ViewAccountViewModel
    {
        public int Id { get; set; }

        public int OwnerId { get; set; }

        public ViewOwnerViewModel Owner { get; set; }
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Account Value")]
        public decimal AccountValue { get; set; }
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Account Name")]
        public string AccountName { get; set; }
        public bool Selected { get; set; }
    }

    public class CreateBankAccountViewModel : ViewAccountViewModel
    {
    }

    public class EditBankAccountViewModel : ViewAccountViewModel
    {
    }

}