using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Deposit;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Tenant;
using HossamFullAuth.ViewModels.Unit;
using HossamFullAuth.ViewModels.Validations;
using HossamFullAuth.ViewModels.Project;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Contract
{
    public class ViewContractViewModel
    {
        public int Id { get; set; }
        public Guid Version { get; set; }
        //
        [Display(Name = "Create Contract Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
        [DataType(DataType.Date, ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "DateValidation")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public DateTime CreateDate { get; set; } = DateTime.Now;
        //
        [Display(Name = "Start Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
        [DataType(DataType.Date, ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "DateValidation")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public DateTime StartDate { get; set; }
        //
        [Display(Name = "End Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [DataType(DataType.Date, ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "DateValidation")]
        //[NotInPast(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "NotInPastValidation")]
        public DateTime EndDate { get; set; }
        //
        [Display(Name = "Unit")]
        public int UnitId { get; set; }
        //
        [Display(Name = "Unit")]
        public ViewUnitViewModel? Unit { get; set; }
        [Display(Name = "Additional Units")]
        public List<int> AdditionalUnitIds { get; set; } = new();
        [ValidateNever]
        public IReadOnlyList<ViewUnitViewModel> AdditionalUnits { get; set; } = [];
        //
        [Display(Name = "Tenant")]
        public int TenantId { get; set; }
        //
        [Display(Name = "Tenant")]
        public ViewTenantViewModel? Tenant { get; set; }
        //
        [Display(Name = "Contract Amount")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        public decimal ContractAmount { get; set; }
        //
        [Display(Name = "Tawtheeq No")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string TawtheeqNo { get; set; }
        //
        [Display(Name = "No Of Payments")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        public int NoOfPayments { get; set; }
        [ValidateNever]
        public int RentInstallmentCount { get; set; }
        [ValidateNever]
        public int RemainingDays { get; set; }
        //
        [Display(Name = "Type Of Payment")]
        public TypeOfPayment TypeOfPayment { get; set; }
        [Display(Name = "Taxes Status")]
        public HossamFullAuthTaxes HossamFullAuthTaxes { get; set; }
        ////---------------
        [Display(Name = "Deposit")]
        public int DepositId { get; set; }
        //
        [Display(Name = "Deposit")]
        public ViewDepositViewModel? Deposit { get; set; }
        //
        [Display(Name = "Contract State")]
        public ContractState ContractState { get; set; }
        //
        [Display(Name = "Payments")]
        public ICollection<ViewPaymentViewModel> Payments { get; set; }
        //
        [Display(Name = "Sign Attachment")]
        public string? SignAtt { get; set; }
        //
        [Display(Name = "Tawtheeq Attachment")]
        public string? TawtheeqAtt { get; set; }
        public bool IsSend { get; set; } = false;
        public DateTime? SendDate { get; set; }
        [Display(Name = "Invoice No")]
        public string? InvoiceNo { get; set; }

        //
        [Display(Name = "Notes")]
        [DataType(DataType.MultilineText)]
        public string? Notes { get; set; }

        [DataType(DataType.Date)]
        public DateTime? ActualTerminationDate { get; set; }
        public string? TerminationReason { get; set; }

        [ValidateNever]
        public int? ActiveLegalCaseId { get; set; }
        [ValidateNever]
        public string? ActiveLegalCaseNumber { get; set; }
        [ValidateNever]
        public LegalCaseStatus? ActiveLegalCaseStatus { get; set; }
        //
        [ValidateNever]
        public IReadOnlyList<ViewProjectViewModel> ProjectOptions { get; set; } = [];
        [ValidateNever]
        public IReadOnlyList<ViewUnitViewModel> UnitOptions { get; set; } = [];
        [ValidateNever]
        public IReadOnlyList<ViewTenantViewModel> TenantOptions { get; set; } = [];
        //
        public ViewContractViewModel()
        {
            Payments = new HashSet<ViewPaymentViewModel>();
        }

    }
}
