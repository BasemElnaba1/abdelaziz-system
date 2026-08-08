using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public class ViewSupplierExpensesReportViewModel
    {
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime Date { get; set; }
        public string DateStr
        {
            get
            {
                return Date.ToString("dd/MM/yyyy");
            }
        }
        public string Project { get; set; }
        public string Unit { get; set; }
        public string Service { get; set; }
        public decimal Amount { get; set; }
        public int Incrment { get; set; }
    }
}