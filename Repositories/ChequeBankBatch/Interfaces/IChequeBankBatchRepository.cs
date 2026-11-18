using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;

namespace HossamFullAuth.Repositories.ChequeBankBatch.Interfaces;

public interface IChequeBankBatchRepository : IRepository<Models.Entities.ChequeBankBatch>
{
    Models.Entities.ChequeBankBatch? GetWithDetails(int id);
    IReadOnlyList<Models.Entities.ChequeBankBatch> GetAllWithDetails();
}
