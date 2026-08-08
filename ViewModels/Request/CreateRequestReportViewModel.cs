using HossamFullAuth.Models.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Request
{
    public class CreateRequestReportViewModel
    {
        [Display(Name = "Project")]
        public int ProjectId { get; set; }
        [Display(Name = "Unit")]
        public int UnitId { get; set; }
        [Display(Name = "Supplier")]
        public int SupplierId { get; set; }

        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{yyyy-MM-dd}")]
        [Required]
        public DateTime FromDate { get; set; }

        [DataType(DataType.Date)]
        [Required]
        public DateTime ToDate { get; set; }

        public StateOfRequest State { get; set; }
    }
}