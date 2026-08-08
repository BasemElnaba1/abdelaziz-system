using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public class CreateDebitsReportViewModel
    {
        [Display(Name = "Project")]
        [Required]
        public int ProjectId { get; set; }

        public string ProjectName { get; set; }

        [Display(Name ="Account")]
        [Required]
        public int AccountId { get; set; }
        public string AccountName { get; set; }

        [DataType(DataType.Date)]
        [Required]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime FromDate { get; set; }

        [DataType(DataType.Date)]
        [Required]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime ToDate { get; set; }
    }
}