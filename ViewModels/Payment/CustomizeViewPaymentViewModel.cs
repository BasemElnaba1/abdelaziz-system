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
    public class CustomizeViewPaymentViewModel: CustomizeViewContractViewModel
    {
        public int PaymnetId { get; set; }
        public Guid Version { get; set; }
        public string ProjectBankAccountName { get; set; } = string.Empty;
        //
        [Display(Name = "Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [DataType(DataType.Date, ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "DateValidation")]
        public DateTime Date { get; set; }
        //
        [Display(Name = "Date Of Collect")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [DataType(DataType.Date, ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "DateValidation")]
        public DateTime? DateOfCollect { get; set; }
        //
        [Display(Name = "Date Of Collect")]
        public string? DateOfCollectStr => DateOfCollect?.ToString("yyyy-MM-dd");
        [Display(Name = "Payment Date")]
        public string PaymentDate => Date.ToString("yyyy-MM-dd");

        //
        [Display(Name = "Amount")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation", ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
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
        public bool HasReliableChequeWorkflow { get; set; }
        public bool IsCashOnHand => TypeOfPayment == TypeOfPayment.Cash
            && FinancialCollectionStatus == FinancialCollectionStatus.Collected
            && Cash != null
            && !Cash.DateInsideAccount.HasValue;
        public bool IsCashTransferredToBank => TypeOfPayment == TypeOfPayment.Cash
            && Cash?.DateInsideAccount != null;
        //
        [Display(Name = "State")]
        public string StateStr => State.ToString();
        //

        [Display(Name = "Type")]
        public PaymentType Type { get; set; }
        //
        [Display(Name = "Type")]
        public string TypeStr => Type.ToString();

        [Display(Name = "Type Of Payment")]
        public new TypeOfPayment TypeOfPayment { get; set; }
        //
        [Display(Name = "Type Of Payment")]
        public string TypeOfPaymentStr => TypeOfPayment.ToString();

        //
        public ViewCashViewModel Cash { get; set; }
        public ViewChequeViewModel Cheque { get; set; }
        public ViewTransferViewModel Transfer { get; set; }

        //
        public decimal UnitExpenses { get; set; }
        public decimal GeneralExpenses { get; set; }


    }
}
