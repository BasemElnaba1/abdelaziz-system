using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Deposit.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Deposit.Repository
{
using Cash = HossamFullAuth.Models.Entities.Cash;
using Cheque = HossamFullAuth.Models.Entities.Cheque;
using ChequeWithOutDate = HossamFullAuth.Models.Entities.ChequeWithOutDate;
using Deposit = HossamFullAuth.Models.Entities.Deposit;
    public class DepositRepository : Repository<Deposit>, IDepositRepository
    {
        public DepositRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<Deposit> GetRecentDeposits()
        {
            return entities.Include(d => d.Cash).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();
        }

        public Deposit GetIncludeCashAndChequeAndWithOutDate(int editContractDepositId)
        {
            return entities.Include(d => d.Cash).Include(d => d.Cheque).Include(d => d.ChequeWithOutDate)
                .FirstOrDefault(w => !w.IsDeleted && w.Id == editContractDepositId);
        }
    }
}
