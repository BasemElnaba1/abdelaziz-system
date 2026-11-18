using System.Collections;
using HossamFullAuth.Models.Entities;
using System.Collections.Generic;
using System;
using System.Threading.Tasks;
using HossamFullAuth.Repositories.Interfaces;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.MultiUnit.Interfaces
{
using MultiUnit = HossamFullAuth.Models.Entities.MultiUnit;
    public interface IMultiUnitRepository : IRepository<MultiUnit>
    {
        IEnumerable<MultiUnit> GetRecentMultiUnits();

        IEnumerable<MultiUnit> GetAllUnitsByContractId(int id);
        Task<IReadOnlyList<MultiUnit>> GetForMainReportAsync(
            int projectId,
            DateTime fromDate,
            DateTime toDate,
            CancellationToken cancellationToken = default, IReadOnlyCollection<int>? unitIds = null);
        Task<IReadOnlyList<ViewModels.Report.UnitFinancialContractQueryRow>>
            GetForUnitFinancialHistoryAsync(
                int unitId,
                CancellationToken cancellationToken = default);
    }
}
