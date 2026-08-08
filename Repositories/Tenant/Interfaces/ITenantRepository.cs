using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Tenant.Interfaces
{
using Tenant = HossamFullAuth.Models.Entities.Tenant;
    public interface ITenantRepository : IRepository<Tenant>
    {
        IEnumerable<Tenant> GetRecentTenant();
        bool InRelations(int id);
        IEnumerable<Tenant> GetAllNotDeletedIncludeIdeIdentificationsAndContracts();
        Tenant GetIncludeIdeIdentificationsAndContracts(int id);
        IEnumerable<Tenant> GetAllNotDeletedIncludeIdeIdentifications();
    }
}
