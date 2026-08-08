using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Owner.Interfaces
{
using Owner = HossamFullAuth.Models.Entities.Owner;
    public interface IOwnerRepository : IRepository<Owner>
    {
        IEnumerable<Owner> GetRecentOwnerOwners();
        bool InRelations(int id);
        bool IsExist(string name);
        IEnumerable<Owner> GetAllNotDeletedIncludeProjects();
    }
}
