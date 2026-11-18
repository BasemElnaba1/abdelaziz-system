using HossamFullAuth.Models.Entities;
using System.Collections.Generic;
using HossamFullAuth.Repositories.Interfaces;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.CaseContract.Interfaces
{
using CaseContract = HossamFullAuth.Models.Entities.CaseContract;
using CloseContract = HossamFullAuth.Models.Entities.CloseContract;
    public interface ICaseContractRepository : IRepository<CaseContract>
    {
        IEnumerable<CaseContract> GetRecentCaseContract();
        CaseContract GetByContractId(int id);
        Task<IReadOnlyList<CaseContract>> GetForMainReportAsync(
            IReadOnlyCollection<int> contractIds,
            CancellationToken cancellationToken = default);
    }
}
