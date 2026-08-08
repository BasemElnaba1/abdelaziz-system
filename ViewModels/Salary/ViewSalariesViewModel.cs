using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Salary
{
    public class ViewSalariesViewModel
    {
        public int Id { get; set; }
        public decimal Ammount { get; set; }
        public string State { get; set; }

        [DataType(DataType.Date)]
        public DateTime Date { get; set; }

        public decimal Percentage { get; set; }
        public string AccountName { get; set; }
    }
}