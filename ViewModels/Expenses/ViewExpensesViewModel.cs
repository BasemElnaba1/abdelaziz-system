using HossamFullAuth.ViewModels.Account;
using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.SupplierContractViewModel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public class ViewExpensesViewModel
    {
        public int Id { get; set; }
        [Required]
        public decimal Amount { get; set; }

        [Display(Name ="Receipt Attachment")]
        public HttpPostedFileBase UploadReceiptAtt { get; set; }
        public string ReceiptAtt { get; set; }
        [Required]
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime Date { get; set; }
        [Display(Name = "Clear")]
        public bool IsDone { get; set; }

        [Display(Name = "Approval Attachment")]
        public HttpPostedFileBase UploadApprovalAtt { get; set; }
        public string ApprovalAtt { get; set; }
        public int? SupplierContractId { get; set; }
        public ViewSupplierContractViewModel SupplierContract { get; set; }
        public ViewRequestViewModel Request { get; set; }
        public int? RequestId { get; set; }
        public string Description { get; set; }

        [Display(Name ="Bank Account")]
        public int? BankAccountId { get; set; }
        public ViewAccountViewModel Account { get; set; }
    }
}