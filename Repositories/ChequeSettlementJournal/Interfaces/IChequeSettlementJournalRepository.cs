using HossamFullAuth.Models.Entities;

namespace HossamFullAuth.Repositories.ChequeSettlementJournal.Interfaces;

public interface IChequeSettlementJournalRepository
{
    void Add(Models.Entities.ChequeSettlementJournal settlement);
    bool ExistsForCheque(int chequeId);
    Models.Entities.ChequeSettlementJournal? GetByChequeId(int chequeId);
}
