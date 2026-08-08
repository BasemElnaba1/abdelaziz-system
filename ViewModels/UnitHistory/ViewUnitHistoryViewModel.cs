using System;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Unit;

namespace HossamFullAuth.ViewModels.UnitHistory
{
    public class ViewUnitHistoryViewModel
    {
        public int Id { get; set; }
        [Display(Name = "Unit")]
        public int UnitId { get; set; }
        [Display(Name = "Unit")]
        public ViewUnitViewModel Unit { get; set; }
        [Display(Name = "Date")]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}")]
        [DataType(DataType.Date)]
        public DateTime Date { get; set; }
        [Display(Name = "State")]
        public UnitState State { get; set; }
    }
}