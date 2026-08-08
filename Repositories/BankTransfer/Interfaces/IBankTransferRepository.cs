using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.BankTransfer.Interfaces
{
using Transfer = HossamFullAuth.Models.Entities.Transfer;
    public interface IBankTransferRepository : IRepository<Transfer>
    {
        IEnumerable<Transfer> GetRecentBankTransfers();
        Transfer Get(int? bankTransferId);
    }
}
