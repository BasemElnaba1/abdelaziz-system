using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public class ExpensesExelViewModel
    {
        public int Id { get; set; }
        [Display(Name = "Supplier")]
        public string SupplierName { get; set; }
        [Display(Name = "Employee")]
        public string Employee { get; set; }
        [Display(Name = "Project")]
        public string ProjectName { get; set; }
        [Display(Name = "Unit")]
        public string UnitName { get; set; }
        [DataType(DataType.Date)]
        public DateTime Date { get; set; }
        public decimal Amount { get; set; }
        public string Account { get; set; }
        //[Display(Name = "Request")]
        //public bool RequestDetails { get; set; }
        //[Display(Name = "Contract")]
        //public bool SupplierContractDetails { get; set; }

        public string Type { get; set; }
        //public bool IsDone { get; set; }
        public string State { get; set; }
    }
}