using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Tenant.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Tenant.Repository
{
using Tenant = HossamFullAuth.Models.Entities.Tenant;
    public class TenantRepository : Repository<Tenant>, ITenantRepository
    {
        public TenantRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<Tenant> GetRecentTenant()
        {
            return entities.Include(d => d.TenantIdentifications).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();

        }

        public bool InRelations(int id)
        {
            return entities.Any(tenant => tenant.Id == id
                                          && !tenant.IsDeleted
                                          && tenant.Contracts.Any(contract => !contract.IsDeleted
                                              && contract.ContractState == Models.Enums.ContractState.New));
        }

        public IEnumerable<Tenant> GetAllNotDeletedIncludeIdeIdentificationsAndContracts()
        {
            return entities.AsNoTracking().Include(c => c.TenantIdentifications).Include(c => c.Contracts)
                .Where(r => r.IsDeleted == false).ToList();
        }

        public Tenant GetIncludeIdeIdentificationsAndContracts(int id)
        {
            return entities.Include(c => c.TenantIdentifications).Include(c => c.Contracts)
                .FirstOrDefault(r => r.IsDeleted == false && r.Id == id);
        }

        public IEnumerable<Tenant> GetAllNotDeletedIncludeIdeIdentifications()
        {
            return entities.Include(c => c.TenantIdentifications)
                .Where(r => !r.IsDeleted).ToList();
        }
    }
}
