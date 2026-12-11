using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Contract;
using System;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Cash;
using HossamFullAuth.ViewModels.Cheque;
using HossamFullAuth.ViewModels.Transfer;
using HossamFullAuth.ViewModels.UI;

namespace HossamFullAuth.ViewModels.Payment
{
    public class ViewPaymentViewModel
    {
        public int Id { get; set; }
        public string ScheduledChequeBankName { get; set; } = string.Empty;
        public string ScheduledChequeNumber { get; set; } = string.Empty;
        public string ScheduledTransferReference { get; set; } = string.Empty;
        public int? TargetAccountId { get; set; }
        public string? TargetAccountName { get; set; }
        public string? RoutingPrimaryBankName { get; set; }
        public string? RoutingCashBoxName { get; set; }
        public bool HasCashBox { get; set; }
        public bool CanSwitchMethod { get; set; }
        public bool IsMethodHardLocked { get; set; }
        public string? MethodLockReason { get; set; }
        public Guid Version { get; set; }
        public DateTime? ObligationPeriodStart { get; set; }
        public DateTime? ObligationPeriodEnd { get; set; }
        //
        [Display(Name = "Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [DataType(DataType.Date, ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "DateValidation")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public DateTime Date { get; set; }
        //
        [Display(Name = "Amount")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        public decimal Amount { get; set; }
        //
        [Display(Name = "State")]
        public State State { get; set; }
        public FinancialStatusBadgeModel StatusBadge { get; set; } =
            new("Pending", FinancialStatusTone.Warning);
        public PaymentPresentationModel Presentation { get; set; } =
            PaymentPresentationModel.Create(
                HossamFullAuth.Models.Enums.State.PendingPayment,
                HossamFullAuth.Models.Enums.TypeOfPayment.Cash,
                DateTime.Today,
                DateTime.Today,
                false);
        public FinancialCollectionStatus FinancialCollectionStatus { get; set; } =
            FinancialCollectionStatus.ReviewRequired;
        public DateTime? FinancialCollectionDate { get; set; }
        [Display(Name = "Type Of Payment")]
        public TypeOfPayment TypeOfPayment { get; set; }
        public bool AllowMethodChange { get; set; }
        public TypeOfPayment? OriginalTypeOfPayment { get; set; }
        public string? ReplacedChequeNumber { get; set; }
        public int? LegalCaseId { get; set; }
        public string? LegalCaseNumber { get; set; }
        public DateTime? VoidedAt { get; set; }
        public string? VoidReason { get; set; }
        //
        [Display(Name = "Type")]
        public PaymentType Type { get; set; }
        //
        [Display(Name = "Notes")]
        [DataType(DataType.MultilineText)]
        public string? Notes { get; set; }
        //
        [Display(Name = "Contract")]
        public int ContractId { get; set; }
        [Display(Name = "Contract")]
        public ViewContractViewModel? Contract { get; set; }
        //---------------
        public int? ChqeueId { get; set; }
        public ViewChequeViewModel? Chqeue { get; set; }
        //---------------

        public int? TransferId { get; set; }
        public ViewTransferViewModel? Transfer { get; set; }
        //---------------

        public int? CashId { get; set; }
        public ViewCashViewModel? Cash { get; set; }
    }
}
