using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Owner;
using HossamFullAuth.ViewModels.Unit;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Account;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HossamFullAuth.ViewModels.Project
{
    public class ViewProjectViewModel : IValidatableObject
    {
        public int Id { get; set; }
        [Display(Name = "Property image")]
        public IFormFile? ImageUpload { get; set; }
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever, ValidateNever]
        public string? ImagePath { get; set; }
        //
        [Display(Name = "Name")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Name { get; set; }
        //
        [Display(Name = "Address")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Address { get; set; }
        //
        [Display(Name = "Emirate")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public Emirate Emirates { get; set; }
        //
        [Display(Name = "PRP No")]
        // ReSharper disable once InconsistentNaming
        public string? PRPNo { get; set; }
        //
        [Display(Name = "Plot No")]
        public string? PlotNo { get; set; }
        [Display(Name = "Land No")]
        public string? LandNo { get; set; }
        //
        [Display(Name = "Electricity & Water Accounts")]
        public List<string> ElectricityAndWaterAccounts { get; set; } = [string.Empty];

        // Retained for compatibility with existing projections that still consume
        // the original single database field. Create/Edit bind the collection above.
        [ValidateNever]
        public string ElectricityAndWaterAcoount { get; set; } = string.Empty;
        //
        [Display(Name = "Type Of Project")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public TypeOfProject TypeOfProject { get; set; }
        //
        [Display(Name = "No Of Units")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        public int NoofUnits { get; set; }
        //
        [Display(Name = "Units")]
        public ICollection<ViewUnitViewModel>? Units { get; set; }
        //
        [Display(Name = "Owner")]
        public int? OwnerId { get; set; }
        //
        [Display(Name = "Owner")]
        public ViewOwnerViewModel? Owner { get; set; }
        //
        [Display(Name = "Project Owners")]
        public IReadOnlyList<ProjectOwnerSummaryViewModel> ProjectOwners { get; set; } = [];
        //
        // Shared by the existing Project Create/Edit ownership editor. Project details
        // continue to use ProjectOwners above as the read-only projection.
        public List<ProjectOwnerEditViewModel> ProjectOwnerships { get; set; } = [];
        //
        [ValidateNever]
        public IReadOnlyList<ProjectOwnerOptionViewModel> OwnerOptions { get; set; } = [];
        //
        [Display(Name = "Units Count")]
        public int UnitsCount { get; set; } = 0;
        [ValidateNever]
        public int RemainingUnits { get; set; }
        [ValidateNever]
        public decimal AssignedOwnershipPercentage { get; set; }
        [ValidateNever]
        public decimal RemainingOwnershipPercentage { get; set; }
        //
        [Display(Name = "Primary Bank Account")]
        [Required(ErrorMessage = "Select a primary bank account.")]
        public int? BankAccountId { get; set; }
        //
        [Display(Name = "Cash Collection Account (Cash Box)")]
        public int? CashCollectionAccountId { get; set; }
        //
        [Display(Name = "Bank Account")]
        public ViewAccountViewModel? BankAccount { get; set; }
        //
        [ValidateNever]
        public IReadOnlyList<ViewAccountViewModel> BankAccountOptions { get; set; } = [];

        [ValidateNever]
        public IReadOnlyList<ViewAccountViewModel> BankOnlyAccountOptions { get; set; } = [];

        [ValidateNever]
        public IReadOnlyList<ViewAccountViewModel> CashAccountOptions { get; set; } = [];

        [ValidateNever]
        public List<int> AdditionalBankAccountIds { get; set; } = [];

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (ElectricityAndWaterAccounts == null || ElectricityAndWaterAccounts.Count == 0)
            {
                yield return new ValidationResult(
                    "Enter at least one electricity and water account.",
                    [nameof(ElectricityAndWaterAccounts)]);
                yield break;
            }

            for (var index = 0; index < ElectricityAndWaterAccounts.Count; index++)
            {
                if (string.IsNullOrWhiteSpace(ElectricityAndWaterAccounts[index]))
                {
                    yield return new ValidationResult(
                        "Account number is required.",
                        [$"{nameof(ElectricityAndWaterAccounts)}[{index}]"]);
                }
            }
        }
    }

    public sealed class ProjectOwnerSummaryViewModel
    {
        public int OwnerId { get; init; }
        public string OwnerName { get; init; } = string.Empty;
        public decimal OwnershipPercentage { get; init; }
    }
}
