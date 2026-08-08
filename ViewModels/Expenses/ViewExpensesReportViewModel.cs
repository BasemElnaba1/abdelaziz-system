using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public class ViewExpensesReportViewModel : ViewExpensesViewModel
    {
        [Display(Name = "Supplier")]
        public string SupplierName { get; set; }

        [Display(Name = "Project")]
        public string ProjectName { get; set; }

        [Display(Name = "Unit")]
        public string UnitName { get; set; }

        [Display(Name = "Request")]
        public string RequestDetails { get; set; }

        [Display(Name = "Contract")]
        public string SupplierContractDetails { get; set; }

        public string State { get; set; }

        [Display(Name ="Account")]
        public string AccountName { get; set; }
        public string Employee { get; set; }


    }
}