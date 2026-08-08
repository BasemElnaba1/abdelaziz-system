using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Deposit.Interfaces
{
using Deposit = HossamFullAuth.Models.Entities.Deposit;
    public interface IDepositRepository : IRepository<Deposit>
    {
        IEnumerable<Deposit> GetRecentDeposits();
        Deposit GetIncludeCashAndChequeAndWithOutDate(int editContractDepositId);
    }
}
