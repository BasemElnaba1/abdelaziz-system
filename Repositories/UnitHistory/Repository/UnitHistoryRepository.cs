using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.UnitHistory.Interfaces;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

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

        public async Task<IReadOnlyList<ViewModels.Report.UnitStatusHistoryQueryRow>>
            GetForFinancialHistoryAsync(
                int unitId,
                CancellationToken cancellationToken = default) => await entities.AsNoTracking()
            .Where(history => !history.IsDeleted && history.UnitId == unitId)
            .OrderBy(history => history.Date)
            .ThenBy(history => history.Id)
            .Select(history => new ViewModels.Report.UnitStatusHistoryQueryRow(
                history.Date,
                history.State))
            .ToListAsync(cancellationToken);
    }
}
