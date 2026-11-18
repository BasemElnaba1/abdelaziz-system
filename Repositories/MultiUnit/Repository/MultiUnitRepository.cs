using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.MultiUnit.Interfaces;
using System.Collections.Generic;
using System.Linq;
using System;
using System.Threading.Tasks;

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

        public async Task<IReadOnlyList<MultiUnit>> GetForMainReportAsync(
            int projectId,
            DateTime fromDate,
            DateTime toDate,
            CancellationToken cancellationToken = default, IReadOnlyCollection<int>? unitIds = null)
        {
            return await entities.AsNoTracking()
                .Include(link => link.Unit)
                .Include(link => link.Contract)
                .Where(link => unitIds == null || unitIds.Contains(link.UnitId))
                .Where(link => !link.IsDeleted
                               && !link.Unit.IsDeleted
                               && !link.Contract.IsDeleted
                               && link.Unit.ProjectId == projectId
                               && link.Contract.StartDate <= toDate
                               && link.Contract.EndDate >= fromDate)
                .OrderBy(link => link.UnitId)
                .ThenBy(link => link.Contract.StartDate)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ViewModels.Report.UnitFinancialContractQueryRow>>
            GetForUnitFinancialHistoryAsync(
                int unitId,
                CancellationToken cancellationToken = default) => await entities.AsNoTracking()
            .Where(link => !link.IsDeleted
                           && link.UnitId == unitId
                           && !link.Contract.IsDeleted
                           && !link.Contract.Tenant.IsDeleted)
            .OrderBy(link => link.Contract.StartDate)
            .ThenBy(link => link.ContractId)
            .Select(link => new ViewModels.Report.UnitFinancialContractQueryRow(
                link.ContractId,
                link.Contract.Tenant.FirstName + " " + link.Contract.Tenant.LastName,
                link.Contract.StartDate,
                link.Contract.EndDate,
                link.Contract.ContractAmount,
                link.Contract.ContractState,
                false))
            .ToListAsync(cancellationToken);
    }
}
