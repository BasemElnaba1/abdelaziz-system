using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.TypeOfService.Interfaces;
using System.Collections.Generic;
using System.Linq;

namespace HossamFullAuth.Repositories.TypeOfService.Repository
{
using SupplierServices = HossamFullAuth.Models.Entities.SupplierServices;
using TypeOfService = HossamFullAuth.Models.Entities.TypeOfService;
    public class TypeOfServiceRepository : Repository<Models.Entities.TypeOfService>, ITypeOfServiceRepository
    {
        public TypeOfServiceRepository(DbContext context) : base(context)
        {

        }

        public List<Models.Entities.TypeOfService> GetAllServices()
        {
            return entities.AsNoTracking()
                .Where(n => !n.IsDeleted)
                .Include(n => n.SupplierServices)
                .ThenInclude(link => link.Supplier)
                .OrderBy(n => n.Name)
                .ToList();
        }
    }
}
