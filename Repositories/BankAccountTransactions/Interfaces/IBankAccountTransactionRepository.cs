using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;

namespace HossamFullAuth.Repositories.BankAccountTransactions.Interfaces;

public interface IBankAccountTransactionRepository
{
    void Add(BankAccountTransaction transaction);
    void AddBaseline(BankAccountLedgerBaseline baseline);
    bool Exists(BankAccountTransactionType type, int sourceId);
}
