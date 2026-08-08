using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.SalaryBounce
{
    public class ViewBounceViewModel
    {
        public int Id { get; set; }
        [Required]
        public decimal Ammount { get; set; }
        public string State { get; set; }

        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        public DateTime Date { get; set; }
        public int EmployeeId { get; set; }
        public Employee.ViewEmployeeViewModel Employee { get; set; }
    }
}