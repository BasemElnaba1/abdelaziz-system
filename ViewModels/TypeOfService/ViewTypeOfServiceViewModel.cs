using HossamFullAuth.ViewModels.Supplier;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.TypeOfService
{
    public class ViewTypeOfServiceViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public ICollection<ViewSupplierViewModel> Suppliers { get; set; }

        public ViewTypeOfServiceViewModel()
        {
            Suppliers = new HashSet<ViewSupplierViewModel>();
        }
    }
}