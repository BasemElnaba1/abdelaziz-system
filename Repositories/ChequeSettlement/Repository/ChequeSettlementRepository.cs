using HossamFullAuth.Repositories.ChequeSettlement.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Repositories.ChequeSettlement.Repository;

using ChequeSettlementEntity = HossamFullAuth.Models.Entities.ChequeSettlement;

public sealed class ChequeSettlementRepository(DbContext context)
    : Repository<ChequeSettlementEntity>(context), IChequeSettlementRepository
{
    public IReadOnlyList<ChequeSettlementEntity> GetByChequeId(int chequeId) =>
        entities.AsNoTracking()
            .Include(item => item.TargetBankAccount)
            .Include(item => item.ReplacementCheque)
            .Where(item => !item.IsDeleted && item.ChequeId == chequeId)
            .OrderByDescending(item => item.PaymentDate)
            .ThenByDescending(item => item.Id)
            .ToList();

    public ChequeSettlementEntity? GetByReplacementChequeId(int replacementChequeId) =>
        entities
            .Include(item => item.Cheque)
            .Include(item => item.TargetBankAccount)
            .FirstOrDefault(item => !item.IsDeleted && item.ReplacementChequeId == replacementChequeId);

    public ChequeSettlementEntity? GetByIdWithDetails(int id) =>
        entities.AsNoTracking()
            .Include(item => item.Cheque)
            .Include(item => item.TargetBankAccount)
            .Include(item => item.ReplacementCheque)
            .FirstOrDefault(item => !item.IsDeleted && item.Id == id);
}

