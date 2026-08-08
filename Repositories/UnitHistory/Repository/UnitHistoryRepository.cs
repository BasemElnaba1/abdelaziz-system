using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.UnitHistory.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.UnitHistory.Repository
{
using Unit = HossamFullAuth.Models.Entities.Unit;
using UnitHistory = HossamFullAuth.Models.Entities.UnitHistory;
    public class UnitHistoryRepository : Repository<UnitHistory>, IUnitHistoryRepository
    {
        public UnitHistoryRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<UnitHistory> GetRecentUnitHistorys()
        {
            return entities.Include(d => d.Unit).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();
        }

        public List<UnitHistory> GetByUnitId(int id)
        {
            return entities.Include(d => d.Unit).Where(w => !w.IsDeleted&&w.UnitId==id).OrderBy(o => o.CreateDate).ToList();
        }
    }
}
