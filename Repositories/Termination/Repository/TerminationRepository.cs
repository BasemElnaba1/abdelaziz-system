using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Termination.Interfaces;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Termination.Repository
{
using Refunds = HossamFullAuth.Models.Entities.Refunds;
using Termination = HossamFullAuth.Models.Entities.Termination;
    public class TerminationRepository : Repository<Termination>, ITerminationRepository
    {
        public TerminationRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<Termination> GetRecentTermination()
        {
            return entities
                .Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();

        }

        public Termination GetByContractId(int id)
        {
            return entities.Include(l => l.Refunds).FirstOrDefault(c => c.IsDeleted == false && c.ContractId == id);
        }

        public async Task<IReadOnlyList<Termination>> GetForMainReportAsync(
            IReadOnlyCollection<int> contractIds,
            CancellationToken cancellationToken = default)
        {
            return await entities.AsNoTracking()
                .Where(item => !item.IsDeleted && contractIds.Contains(item.ContractId))
                .ToListAsync(cancellationToken);
        }
    }
}
