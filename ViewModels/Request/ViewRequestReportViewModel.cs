using HossamFullAuth.Models.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Request
{
    public class ViewRequestReportViewModel
    {

        public int Id { get; set; }

        [Display(Name = "Id")]
        public string UniqueColm { get; set; }

        [DataType(DataType.Date)]
        public DateTime Date { get; set; }

        [Display(Name = "Supplier")]
        public string SupplierName { get; set; }

        [Display(Name = "Project")]
        public string ProjectName { get; set; }

        [Display(Name = "Unit")]
        public string UnitName { get; set; }
        public decimal Amount { get; set; }
        public int NOOfPayment { get; set; }
        public StateOfRequest State { get; set; }


    }
}