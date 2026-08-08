using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Owner;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Account;

namespace HossamFullAuth.ViewModels.Unit
{
    public class CreateProjectDetailsView
    {
        [Display(Name = "Plot No")] public string PlotNo { get; set; }
        [Display(Name = "Land No")] public string LandNo { get; set; }

        [Display(Name = "Address")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Address { get; set; }

        [Display(Name = "Electricity And Water Account")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public string ElectricityAndWaterAcoount { get; set; }

        [Display(Name = "Emirate")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public Emirate Emirates { get; set; }

        [Display(Name = "Owner")] public int OwnerId { get; set; }
        public IEnumerable<ViewOwnerViewModel> Owners { get; set; }

        [Display(Name = "Account Name")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public int BankAccountId { get; set; }

        [Display(Name = "Bank Account")] public ViewAccountViewModel BankAccount { get; set; }

        public CreateProjectDetailsView()
        {
            Owners = new List<ViewOwnerViewModel>();

        }
    }
}