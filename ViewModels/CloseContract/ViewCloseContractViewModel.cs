using System;
using HossamFullAuth.ViewModels.Contract;
using System.ComponentModel.DataAnnotations;
using System.Web;

namespace HossamFullAuth.ViewModels.CloseContract
{
    public class ViewCloseContractViewModel
    {
        public int Id { get; set; }
        
        [Display(Name = "Date")]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime Date { get; set; }
        //
        [Display(Name = "Water And Electricity Bill Attachment")]
        public string WaterAndElectriyBill { get; set; }
        [Display(Name = "Water And Electricity Bill Attachment")]
        public HttpPostedFileBase WaterAndElectriyBillAtt { get; set; }
        //
        [Display(Name = "Expenses Bill Attachment")]
        public string ExpensesBill { get; set; }
        [Display(Name = "Expenses Bill Attachment")]
        public HttpPostedFileBase ExpensesBillAtt { get; set; }
        //
        [Display(Name = "Contract Closing Form Attachment")]
        public string ContractClosingForm { get; set; }
        [Display(Name = "Contract Closing Form Attachment")]
        public HttpPostedFileBase ContractClosingFormAtt { get; set; }
        //
        public int ContractId { get; set; }
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public ViewContractViewModel? Contract { get; set; }
    }
}
