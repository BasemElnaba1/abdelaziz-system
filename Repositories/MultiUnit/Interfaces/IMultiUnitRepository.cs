using System.Collections;
using HossamFullAuth.Models.Entities;
using System.Collections.Generic;
using HossamFullAuth.Repositories.Interfaces;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.MultiUnit.Interfaces
{
using MultiUnit = HossamFullAuth.Models.Entities.MultiUnit;
    public interface IMultiUnitRepository : IRepository<MultiUnit>
    {
        IEnumerable<MultiUnit> GetRecentMultiUnits();

        IEnumerable<MultiUnit> GetAllUnitsByContractId(int id);
    }
}
