using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public class CreateExpensesReportViewModel
    {
        [Display(Name = "Project")]
        public int ProjectId { get; set; }
        [Display(Name = "Unit")]
        public int UnitId { get; set; }
        [Display(Name = "Supplier")]
        public int SupplierId { get; set; }

        [DataType(DataType.Date)]
        [Required]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime FromDate { get; set; }

        [DataType(DataType.Date)]
        [Required]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime ToDate { get; set; }

        public string State { get; set; }

        public int Account { get; set; }


    }
}