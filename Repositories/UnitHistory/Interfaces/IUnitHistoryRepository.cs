using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.UnitHistory.Interfaces
{
using UnitHistory = HossamFullAuth.Models.Entities.UnitHistory;
    public interface IUnitHistoryRepository : IRepository<UnitHistory>
    {
        IEnumerable<UnitHistory> GetRecentUnitHistorys();
        List<UnitHistory> GetByUnitId(int id);
        Task<IReadOnlyList<ViewModels.Report.UnitStatusHistoryQueryRow>> GetForFinancialHistoryAsync(
            int unitId,
            CancellationToken cancellationToken = default);
    }
}
