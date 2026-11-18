using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Unit.Interfaces;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Unit.Repository
{
using Owner = HossamFullAuth.Models.Entities.Owner;
using Project = HossamFullAuth.Models.Entities.Project;
using Unit = HossamFullAuth.Models.Entities.Unit;
    public class UnitRepository : Repository<Unit>, IUnitRepository
    {
        public UnitRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<Unit> GetAllEmptyUnit(int projectId)
        {
            return entities.AsNoTracking().Include(d => d.Project).Include(c => c.Project.Owner)
                .Where(w => !w.IsDeleted && w.State == Models.Enums.UnitState.Vacant && w.Project.Id == projectId)
                .OrderBy(o => o.CreateDate).ToList();
        }

        public IEnumerable<Unit> GetAllOccupiesUnits()
        {
            return entities.AsNoTracking().Include(d => d.Project).Include(c => c.Project.Owner)
                .Where(w => !w.IsDeleted && w.State == Models.Enums.UnitState.Occupied).OrderBy(o => o.CreateDate)
                .ToList();
        }

        public IEnumerable<Unit> GetAllOccupiesUnits(int id)
        {
            return entities.AsNoTracking().Include(d => d.Project)
                .Where(w => !w.IsDeleted && w.State == Models.Enums.UnitState.Occupied && w.ProjectId == id)
                .OrderBy(o => o.CreateDate).ToList();
        }

        public IEnumerable<Unit> GetRecentUnit()
        {
            return entities.AsNoTracking().Include(d => d.Project).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();

        }

        public int NoVacantsUnits()
        {
            return entities.Count(w => !w.IsDeleted && w.State == Models.Enums.UnitState.Vacant);
        }

        public IEnumerable<Unit> GetAllNotDeletedIncludeProjectAndOwner()
        {
            return entities.AsNoTracking().Include(u => u.Project).Include(p => p.Project.Owner).Where(ww => !ww.IsDeleted).ToList();
        }

        public IEnumerable<Unit> UnitsByProject(int id)
        {
            return entities.AsNoTracking().Where(n => n.ProjectId == id && !n.IsDeleted);
        }
        public Unit GetIncludeProjectAndOwner(int id)
        {
            return entities.Include(p => p.Project).Include(p => p.Project.Owner)
                .FirstOrDefault(f => f.IsDeleted == false && f.Id == id);
        }

        public IEnumerable<Unit> GetAllUnitbyProjectId(int id)
        {
            return entities.AsNoTracking().Where(w => !w.IsDeleted && w.ProjectId == id).ToList();
        }

        public IEnumerable<Unit> GetAllOccupiesUnitsByProject(int id)
        {
            return entities.AsNoTracking().Include(d => d.Project)
                .Where(w => !w.IsDeleted && w.ProjectId == id && w.State == Models.Enums.UnitState.Occupied &&
                            w.ProjectId == id).OrderBy(o => o.CreateDate).ToList();
        }

        public async Task<IReadOnlyList<Unit>> GetForMainReportAsync(
            int projectId,
            CancellationToken cancellationToken = default, IReadOnlyCollection<int>? unitIds = null)
        {
            return await entities.AsNoTracking()
                .Where(unit => unitIds == null || unitIds.Contains(unit.Id))
                .Where(unit => !unit.IsDeleted && unit.ProjectId == projectId)
                .OrderBy(unit => unit.Name)
                .ThenBy(unit => unit.Id)
                .ToListAsync(cancellationToken);
        }

        public Task<ViewModels.Report.UnitFinancialHeaderQueryRow?> GetFinancialHistoryHeaderAsync(
            int unitId,
            CancellationToken cancellationToken = default) => entities.AsNoTracking()
            .Where(unit => !unit.IsDeleted
                           && unit.Id == unitId
                           && !unit.Project.IsDeleted)
            .Select(unit => new ViewModels.Report.UnitFinancialHeaderQueryRow(
                unit.Id,
                unit.Name,
                unit.ProjectId,
                unit.Project.Name,
                unit.TypeOfUnit,
                unit.State,
                unit.CreateDate))
            .SingleOrDefaultAsync(cancellationToken);

        public async Task<ViewModels.Dashboard.UnitOccupancyCounts> GetOccupancyCountsAsync(
            CancellationToken cancellationToken = default)
        {
            var counts = await entities.AsNoTracking()
                .Where(unit => !unit.IsDeleted)
                .GroupBy(_ => 1)
                .Select(group => new ViewModels.Dashboard.UnitOccupancyCounts(
                    group.Count(),
                    group.Count(unit => unit.State == Models.Enums.UnitState.Occupied),
                    group.Count(unit => unit.State == Models.Enums.UnitState.Vacant)))
                .SingleOrDefaultAsync(cancellationToken);

            return counts;
        }

        public int CountByProject(int projectId) =>
            entities.Count(unit => !unit.IsDeleted && unit.ProjectId == projectId);
    }
}
