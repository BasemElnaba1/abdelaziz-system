using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.MultiUnit.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.MultiUnit.Repository
{
using Contract = HossamFullAuth.Models.Entities.Contract;
using MultiUnit = HossamFullAuth.Models.Entities.MultiUnit;
using Owner = HossamFullAuth.Models.Entities.Owner;
using Project = HossamFullAuth.Models.Entities.Project;
using Unit = HossamFullAuth.Models.Entities.Unit;
    public class MultiUnitRepository : Repository<MultiUnit>, IMultiUnitRepository
    {
        public MultiUnitRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<MultiUnit> GetRecentMultiUnits()
        {
            return entities.Include(d => d.Unit).Include(d => d.Contract).Where(w => !w.IsDeleted)
                .OrderBy(o => o.CreateDate).ToList();
        }

        public IEnumerable<MultiUnit> GetAllUnitsByContractId(int id)
        {
            return entities.Include(d => d.Unit).Include(l => l.Unit.Project).Include(l => l.Unit.Project.Owner)
                .Where(w => !w.IsDeleted && w.ContractId == id)
                .ToList();
        }
    }
}
