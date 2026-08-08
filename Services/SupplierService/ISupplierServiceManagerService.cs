using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth.Services.SupplierService
{
    public interface ISupplierServiceManagerService
    {
        void CreateList(List<ViewModels.SupplierService.ViewSupplierServiceViewModel> list);
        void DeleteListForSupplier(int id);
        
        void DeleteListForTypeOfService(int id);

        List<ViewModels.SupplierService.ViewSupplierServiceViewModel> GetServicesForSupplier(int id);

    }
}