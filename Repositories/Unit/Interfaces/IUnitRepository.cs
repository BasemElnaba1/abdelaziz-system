using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Unit.Interfaces
{
using Unit = HossamFullAuth.Models.Entities.Unit;
    public interface IUnitRepository : IRepository<Unit>
    {
        IEnumerable<Unit> GetRecentUnit();
        IEnumerable<Unit> GetAllEmptyUnit(int projectId);
        IEnumerable<Unit> GetAllOccupiesUnits();
        IEnumerable<Unit> GetAllOccupiesUnits(int id);
        int NoVacantsUnits();
        IEnumerable<Unit> GetAllNotDeletedIncludeProjectAndOwner();
        Unit GetIncludeProjectAndOwner(int id);

        //-----------haytham---------------//
        IEnumerable<Unit> UnitsByProject(int id);

        //----------Abanob-----------------//
        IEnumerable<Unit> GetAllUnitbyProjectId(int id);
        IEnumerable<Unit> GetAllOccupiesUnitsByProject(int id);
        Task<IReadOnlyList<Unit>> GetForMainReportAsync(
            int projectId,
            CancellationToken cancellationToken = default, IReadOnlyCollection<int>? unitIds = null);
        Task<ViewModels.Report.UnitFinancialHeaderQueryRow?> GetFinancialHistoryHeaderAsync(
            int unitId,
            CancellationToken cancellationToken = default);
        Task<ViewModels.Dashboard.UnitOccupancyCounts> GetOccupancyCountsAsync(
            CancellationToken cancellationToken = default);
        int CountByProject(int projectId);
    }
}
