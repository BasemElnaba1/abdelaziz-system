using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public class CreateSupplierExpensesReportViewModel
    {
        [Display(Name = "Supplier")]
        public int SupplierId { get; set; }

        public string SupplierName { get; set; }
        public int UnitId { get; set; }

        [DataType(DataType.Date)]
        [Required]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime FromDate { get; set; } = DateTime.Now;

        [DataType(DataType.Date)]
        [Required]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime ToDate { get; set; } = DateTime.Now;
    }
}