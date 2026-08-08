using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public class ViewDebtsReportViewModel
    {
        public string Project { get; set; }
        public string Account { get; set; }
        public decimal Ammount { get; set; }

        [DataType(DataType.Date)]
        public DateTime Date { get; set; }
    }
}