using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public class ViewExpensesToCloseViewModel
    {
        public int Id { get; set; }
        [Display(Name ="Supplier")]
        public string SupplierName { get; set; }
        [Display(Name = "PhoneNumber 1")]

        public string PhoneNumber { get; set; }
        [Display(Name = "PhoneNumber 2")]

        public string PhoneNumber2 { get; set; }
        public decimal Ammount { get; set; }

        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime Date { get; set; }
    }
}