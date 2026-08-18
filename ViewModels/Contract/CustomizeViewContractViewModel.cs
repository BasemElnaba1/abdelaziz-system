using HossamFullAuth.Models.Enums;
using System;
using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Contract
{
    //Display Only 
    public class CustomizeViewContractViewModel
    {
        public int ContractId { get; set; }
        //
        [Display(Name = "Project")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public int ProjectId { get; set; }
        [Display(Name = "Project")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public string ProjectName { get; set; }
        [Display(Name = "Owner")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public string OwnerName { get; set; }
        [Display(Name = "Owner")]
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public int OwnerId { get; set; }
        //
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [Display(Name = "Create Date")]
        public DateTime CreateDate { get; set; }
        public string CreateDateString => CreateDate.ToString("yyyy-MM-dd");
        //
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [Display(Name = "Start Date")]
        public DateTime StartDate { get; set; }
        public string StartDateString => StartDate.ToString("yyyy-MM-dd");
        //
        [Display(Name = "End Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; }
        public string EndDateString => EndDate.ToString("yyyy-MM-dd");
        public int RemainingDays { get; set; }
        public bool IsExpiringSoon { get; set; }

        //
        [Display(Name = "Unit")]
        public int UnitId { get; set; }
        //
        [Display(Name = "Unit Name")]
        public string UnitName { get; set; }
        //
        public string UnitState { get; set; }

        [Display(Name = "Tenant")]
        public int TenantId { get; set; }
        //
        [Display(Name = "Tenant Name")]
        public string TenantName { get; set; }
        //
        [Display(Name = "TenantEmail")]
        public string TenantEmail { get; set; }
        //
        [Display(Name = "Tawtheeq No")]
        public string TawtheeqNo { get; set; }
        //
        [Display(Name = "No Of Payments")]
        public int NoOfPayments { get; set; }
        //
        [Display(Name = "Contract Amount")]
        public decimal ContractAmount { get; set; }
        //
        [Display(Name = "Invoice No")]
        public string InvoiceNo { get; set; }
        //
        [Display(Name = "Type Of Payment")]
        public TypeOfPayment TypeOfPayment { get; set; }
        public string TypeOfPaymentString => TypeOfPayment.ToString();
        //
        [Display(Name = "Deposit Type")]
        public DepositType DepositType { get; set; }
        public string DepositTypeString => DepositType.ToString();
        //
        [Display(Name = "Contract State")]
        public ContractState ContractState { get; set; }
        public string ContractStateString => ContractState.ToString();
        //
        [Display(Name = "Status")]
        public string Status { get; set; }
    }
}
