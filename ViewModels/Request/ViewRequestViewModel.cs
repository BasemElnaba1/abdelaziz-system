using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.ViewModels.Project;
using HossamFullAuth.ViewModels.Supplier;
using HossamFullAuth.ViewModels.TypeOfService;
using HossamFullAuth.ViewModels.Unit;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Request
{
    public class ViewRequestViewModel
    {
        [Display(Name = "Id")]
        public string UniqueColm { get; set; }
        public int Id { get; set; }
        public string Type { get; set; }
        public string Description { get; set; }
        [DataType(DataType.Date)]
        [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]

        public DateTime Date { get; set; } = DateTime.Now;
        public string DateStr { get {
                return this.Date.ToShortDateString();
            } }
        public string StateStr { get {
                return State.ToString();
            } }
        public StateOfRequest State { get; set; }
        public int NOOfPayment { get; set; }
        public decimal Amount { get; set; }
        [Required]
        [Display(Name ="Project")]
        public int? ProjectId { get; set; }
        public int? UnitId { get; set; }
        public ViewProjectViewModel Project { get; set; }
        public ViewUnitViewModel Unit { get; set; }

        public int TypeOfServiceId { get; set; }
        public ViewModels.TypeOfService.ViewTypeOfServiceViewModel TypeOfService { get; set; }

        //for Edit only------------------------
        public string ServiceState { get; set; }
        //-------------------------------------

        public ViewSupplierViewModel Supplier { get; set; }
        public int SupplierId { get; set; }
        public ICollection<Models.Entities.Expenses> Expenses { get; set; }

        public string BankAccount { get; set; }
        public int Incrment { get; set; }

        public ViewRequestViewModel()
        {
            Expenses = new HashSet<Models.Entities.Expenses>();
        }

    }
}