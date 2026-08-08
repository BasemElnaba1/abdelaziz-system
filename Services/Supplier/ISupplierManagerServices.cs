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
        List<ViewSupplierViewModel> GetAllSuppliers();
        ViewSupplierViewModel Get(int id);
        void Edit(EditSupplierViewModel supplier);
        bool Delete(int id);
    }
}