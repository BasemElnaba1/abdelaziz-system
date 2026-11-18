using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.SupplierContractViewModel;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Microsoft.AspNetCore.Http;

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
        public Guid Version { get; set; }
        public string ExpensesType { get; set; }
        public string Path { get; set; }

        [Display(Name = "Receipt Attachment")]
        public IFormFile? UploadReceiptAtt { get; set; }

        [Display(Name = "Approval Attachment")]
        public IFormFile? UploadApprovalAtt { get; set; }

        public int? BankAccountId { get; set; }


        //-----------------------------------------------
        public ViewSupplierContractViewModel SupplierContract { get; set; }
        public ViewRequestViewModel Request { get; set; }
    }
}
