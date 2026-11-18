using HossamFullAuth.Models.Entities;
using System.Collections.Generic;
using HossamFullAuth.Repositories.Interfaces;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.CloseContract.Interfaces
{
using CloseContract = HossamFullAuth.Models.Entities.CloseContract;
    public interface ICloseContractRepository : IRepository<CloseContract>
    {
        IEnumerable<CloseContract> GetRecentCloseContract();
        CloseContract GetByContractId(int id);
        Task<IReadOnlyList<CloseContract>> GetForMainReportAsync(
            IReadOnlyCollection<int> contractIds,
            CancellationToken cancellationToken = default);
    }
}
