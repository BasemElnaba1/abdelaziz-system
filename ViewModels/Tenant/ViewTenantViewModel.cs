
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.TenantIdentification;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Tenant
{
    public class ViewTenantViewModel
    {
        public int Id { get; set; }
        [Display(Name = "First Name")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string FirstName { get; set; }
        [Display(Name = "Last Name")]
        public string LastName { get; set; }
        [Display(Name = "Full Name")]
        public string Name => $"{FirstName} {LastName}";
        [Display(Name = "Type")]
        public string TypeStr => Type.ToString();

        [Display(Name = "Type")]
        public Models.Enums.Type Type { get; set; }
        [Display(Name = "Phone No")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string PhoneNo { get; set; }
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Display(Name = "Office Number")]
        public string OfficeNumber { get; set; }

        [EmailAddress(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "EmailAddressValidation")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Email { get; set; }
        [Display(Name = "Passport No")]
        public string? PassportNo { get; set; }//person
        [Display(Name = "ID No")]
        public string? IdNo { get; set; }//person
        [Display(Name = "License No")]
        public string? LicinseNo { get; set; }//comany
        [Display(Name = "Trn No")]
        public string? TrnNo { get; set; }//comany
        [Display(Name = "Contract Count")]
        public int ContractCount { get; set; }
        [Display(Name = "Contracts")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public ICollection<ViewContractViewModel> Contracts { get; set; }
        [Display(Name = "Tenant Identifications")]
        public ICollection<ViewTenantIdentificationViewModel> TenantIdentifications { get; set; }

        //ctor//
        public ViewTenantViewModel()
        {
            Contracts = new HashSet<ViewContractViewModel>();
            TenantIdentifications = new HashSet<ViewTenantIdentificationViewModel>();
        }
    }
}
