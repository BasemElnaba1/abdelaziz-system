using HossamFullAuth.Repositories.ChequeSettlementJournal.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Repositories.ChequeSettlementJournal.Repository;

public sealed class ChequeSettlementJournalRepository(DbContext context)
    : IChequeSettlementJournalRepository
{
    private readonly DbSet<Models.Entities.ChequeSettlementJournal> _settlements =
        context.Set<Models.Entities.ChequeSettlementJournal>();

    public void Add(Models.Entities.ChequeSettlementJournal settlement) =>
        _settlements.Add(settlement);

    public bool ExistsForCheque(int chequeId) =>
        _settlements.AsNoTracking().Any(settlement => settlement.ChequeId == chequeId);

    public Models.Entities.ChequeSettlementJournal? GetByChequeId(int chequeId) =>
        _settlements.AsNoTracking()
            .Include(settlement => settlement.BankAccount)
            .SingleOrDefault(settlement => settlement.ChequeId == chequeId);
}
