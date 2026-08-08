using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.BankTransfer.Interfaces;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.BankTransfer.Repository
{
using Transfer = HossamFullAuth.Models.Entities.Transfer;
    public class BankTransferRepository : Repository<Transfer>, IBankTransferRepository
    {
        public BankTransferRepository(DbContext context) : base(context)
        {
        }

        public Transfer Get(int? bankTransferId)
        {
            return entities.Find(bankTransferId);
        }

        public IEnumerable<Transfer> GetRecentBankTransfers()
        {
            return entities.Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();
        }
    }
}
