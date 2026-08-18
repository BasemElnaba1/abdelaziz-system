using HossamFullAuth.ViewModels.Supplier;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace HossamFullAuth.Services.Supplier
{
    public interface ISupplierManagerServices
    {
        Models.Entities.Supplier CreateNew(CreateSupplierViewModel newSupplier);
        Models.Entities.Supplier CreateWithServices(CreateSupplierViewModel supplier);
        List<ViewSupplierViewModel> GetAllSuppliers();
        ViewSupplierViewModel Get(int id);
        void Edit(EditSupplierViewModel supplier);
        bool EditWithServices(EditSupplierViewModel supplier);
        bool Delete(int id);
        bool DeleteWithServices(int id);
        List<ViewModels.TypeOfService.ViewTypeOfServiceViewModel> GetServiceOptions();
    }
}
