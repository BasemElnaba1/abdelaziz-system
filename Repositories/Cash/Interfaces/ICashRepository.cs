using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Cash.Interfaces
{
using Cash = HossamFullAuth.Models.Entities.Cash;
    public interface ICashRepository : IRepository<Cash>
    {
        IEnumerable<Cash> GetRecentCashs();
        Cash Get(int? cashId);
        //bool InRelations(int id);
        //bool IsExist(string name);
    }
}
