using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Owner;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.Project;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HossamFullAuth.ViewModels.Unit
{
    public class CreateUnitViewModel : ViewUnitViewModel
    {
        [Display(Name = "Individual Unit")]
        public bool IndividualUnit { get; set; }
        //
        [Display(Name = "Address")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public string? Address { get; set; }
        //  
        [Display(Name = "Emirate")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public Emirate Emirates { get; set; }
        //

        [Display(Name = "Electricity And Water Account")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public string? ElectricityAndWaterAcoount { get; set; }

        [Display(Name = "Plot No")]
        public string? PlotNo { get; set; }
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        [Display(Name = "Land No")]
        public string? LandNo { get; set; }
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        //
        [Display(Name = "Owner")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public int OwnerId { get; set; }
        //
        [Display(Name = "Owner")]
        public ViewOwnerViewModel? Owner { get; set; }
        //
        public int NoofUnits { get; set; } = 1;
        public TypeOfProject TypeOfProject { get; set; } = TypeOfProject.Building;
        public int UnitsCount { get; set; } = 1;
        public int BankAccountId { get; set; }

        [Display(Name = "Bank Account")] public ViewAccountViewModel? BankAccount { get; set; }

        [ValidateNever]
        public IReadOnlyList<ViewProjectViewModel> ProjectOptions { get; set; } = [];
    }
}
