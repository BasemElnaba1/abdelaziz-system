using HossamFullAuth.ViewModels.Supplier;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.TypeOfService
{
    public class ViewTypeOfServiceViewModel
    {
        public int Id { get; set; }
        [Display(Name = "Urgent Service")]
        public bool IsUrgent { get; set; }
        public int? ActiveSupplierCount { get; set; }
        [Required, StringLength(200)]
        public string Name { get; set; } = string.Empty;
        public ICollection<ViewSupplierViewModel> Suppliers { get; set; }

        public ViewTypeOfServiceViewModel()
        {
            Suppliers = new HashSet<ViewSupplierViewModel>();
        }
    }
}
