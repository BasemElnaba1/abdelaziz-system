using HossamFullAuth.Repositories.Interfaces;

namespace HossamFullAuth.Repositories.ChequeSettlement.Interfaces;

using ChequeSettlementEntity = HossamFullAuth.Models.Entities.ChequeSettlement;

public interface IChequeSettlementRepository : IRepository<ChequeSettlementEntity>
{
    IReadOnlyList<ChequeSettlementEntity> GetByChequeId(int chequeId);
    ChequeSettlementEntity? GetByReplacementChequeId(int replacementChequeId);
    ChequeSettlementEntity? GetByIdWithDetails(int id);
}

