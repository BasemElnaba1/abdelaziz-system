using HossamFullAuth.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;

namespace HossamFullAuth.Repositories.SupplierServices
{
using SupplierServices = HossamFullAuth.Models.Entities.SupplierServices;
    public interface ISupplierServiceRepository : IRepository<Models.Entities.SupplierServices>
    {
        void DeleteListForSupplier(int id);
        
        void DeleteListForTypeOfService(int id);

        List<Models.Entities.SupplierServices> GetServicesForSupplier(int id);

    }
}
