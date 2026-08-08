using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Salary
{
    public class ViewSalariesToPayViewModel
    {
        public int Id { get; set; }

        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime Date { get; set; }
        public string Employee { get; set; }

        public int EmployeeId { get; set; }
        public decimal Salary { get; set; }
        //public decimal Bounce { get; set; }
        //public decimal Total { get; set; }
    }
}