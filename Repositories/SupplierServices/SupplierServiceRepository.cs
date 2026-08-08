using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;

namespace HossamFullAuth.Repositories.SupplierServices
{
using SupplierServices = HossamFullAuth.Models.Entities.SupplierServices;
using TypeOfService = HossamFullAuth.Models.Entities.TypeOfService;
    public class SupplierServiceRepository : Repository<Models.Entities.SupplierServices>, ISupplierServiceRepository
    {
        public SupplierServiceRepository(DbContext context) : base(context)
        {
        }

        public void DeleteListForSupplier(int id)
        {
            var list = entities.Where(n => n.SupplierId == id);
            entities.RemoveRange(list);
        }

        public void DeleteListForTypeOfService(int id)
        {
            var list = entities.Where(n => n.TypeOfServiceId == id);
            entities.RemoveRange(list);
        }

        public List<Models.Entities.SupplierServices> GetServicesForSupplier(int id)
        {
            return entities.Where(n => n.SupplierId == id).Where(n => n.IsDeleted == false).Include(n => n.TypeOfService).ToList();
        }
    }
}
