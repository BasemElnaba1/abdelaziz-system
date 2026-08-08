using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Report
{
    public class CreateMainReportViewModel
    {
        public int ProjectId { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
    }
}
