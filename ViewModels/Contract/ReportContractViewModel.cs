using System;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Validations;

namespace HossamFullAuth.ViewModels.Contract
{
    public class ReportContractViewModel
    {
        [Display(Name = "Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
        [DataType(DataType.Date, ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "DateValidation")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Date => StartDate.AddDays(-1).ToShortDateString();

        //
        [Display(Name = "Lessor")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Lessor { get; set; }

        //
        [Display(Name = "Tenant Name")] public string TenantName { get; set; }

        [Display(Name = "Tawtheeq No")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public string TawtheeqNo { get; set; }

        //
        [Display(Name = "Tenant Email")]
        [EmailAddress(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "EmailAddressValidation")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public string TenantEmail { get; set; }

        //
        [Display(Name = "LeasedProperty")]
        public string LeasedProperty
        {
            get { return $"{Address} , {Emirates.ToString()}"; }
        }

        //
        [Display(Name = "Address")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Address { get; set; }

        //
        [Display(Name = "Emirate")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public Emirate Emirates { get; set; }

        //
        [Display(Name = "Start Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
        [DataType(DataType.Date, ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "DateValidation")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        public DateTime StartDate { get; set; }

        public string Start => StartDate.ToShortDateString();

        //
        [Display(Name = "End Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        [DataType(DataType.Date, ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "DateValidation")]
        //[NotInPast(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
        //    ErrorMessageResourceName = "NotInPastValidation")]
        public DateTime EndDate { get; set; }

        public string End => EndDate.ToShortDateString();

        //
        [Display(Name = "Contract Amount")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation",
            ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        public decimal ContractAmount { get; set; }

        [Display(Name = "Contract Amount Verbal Representation")]
        public string ContractAmountVerbalRepresentation =>
            Services.Core.NumberToVerbalRepresentation.DecimalToWords(ContractAmount);

        //
        [Display(Name = "Rent")]
        public string Rent => $"{ContractAmount} AED    ( {ContractAmountVerbalRepresentation.ToUpper()} ONLY )";

        //
        [Display(Name = "No Of Payments")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource),
            ErrorMessageResourceName = "RequiredFieldValidation")]
        [Range(minimum: 1, maximum: double.MaxValue, ErrorMessageResourceName = "RangeValidation",
            ErrorMessageResourceType = typeof(Localization.Shared.Resource))]
        public int NoOfPayments { get; set; }

        //
        [Display(Name = "Type Of Payment")] public TypeOfPayment TypeOfPayment { get; set; }

        //
        [Display(Name = "Duration")]
        public string Duration
        {
            get { return $"{CalcuateDate(StartDate, EndDate)} From"; }
        }

        private string CalcuateDate(DateTime startDate, DateTime endDate)
        {
            var days = (endDate - startDate).TotalDays;
            int year = (int) (days / 365);
            string result;
            result = (days - (year * 365)) == 0 ? $"{year} Year" : $"{year} Year and {days - (year * 365)} Day";
            return result;
        }

        //
        [Display(Name = "Terms of Payment")] public string TermsofPayment => $"{NoOfPayments} PAYMENT.{TypeOfPayment}";
    }

    public static class ViewModelToReport
    {
        public static ReportContractViewModel ContractViewModelToReportContractViewModel(
            this ViewContractViewModel contract)
        {
            return new ReportContractViewModel()
            {
                ContractAmount = contract.ContractAmount,
                Address = contract.Unit.Project.Address,
                StartDate = contract.StartDate,
                Emirates = contract.Unit.Project.Emirates,
                EndDate = contract.EndDate,
                Lessor = contract.Unit.Project.Owner.Name,
                NoOfPayments = contract.NoOfPayments,
                TawtheeqNo = contract.Tenant.PhoneNo,
                TenantEmail = contract.Tenant.Email,
                TenantName = contract.Tenant.FirstName + " " + contract.Tenant.LastName,
                TypeOfPayment = contract.TypeOfPayment
            };

        }
    }
}