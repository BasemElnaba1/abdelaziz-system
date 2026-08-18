using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.SupplierContractViewModel;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public sealed record ClearExpensesWorkflowResult(
        bool ReturnToHome,
        int? RelatedId = null,
        string? RelatedType = null);

    public class ClearExpensesViewModel
    {
        public string ProjectName { get; set; }
        public int Id { get; set; }
        public string ExpensesType { get; set; }
        public string Path { get; set; }

        [Display(Name = "Receipt Attachment")]
        public HttpPostedFileBase UploadReceiptAtt { get; set; }

        [Display(Name = "Approval Attachment")]
        public HttpPostedFileBase UploadApprovalAtt { get; set; }

        public int? BankAccountId { get; set; }


        //-----------------------------------------------
        public ViewSupplierContractViewModel SupplierContract { get; set; }
        public ViewRequestViewModel Request { get; set; }
    }
}
