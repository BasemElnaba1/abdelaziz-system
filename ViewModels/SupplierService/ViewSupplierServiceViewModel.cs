using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.SupplierService
{
    public class ViewSupplierServiceViewModel
    {
        public int id { get; set; }
        public int SupplierId { get; set; }
        public int TypeOfServiceId { get; set; }
        public string TypeOfServiceName { get; set; }
        public ViewModels.TypeOfService.ViewTypeOfServiceViewModel TypeOfService { get; set; }
    }
}