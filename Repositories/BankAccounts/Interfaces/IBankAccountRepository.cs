using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Repositories.Interfaces;

namespace HossamFullAuth.Repositories.BankAccounts.Interfaces
{
using BankAccounts = HossamFullAuth.Models.Entities.BankAccounts;
    public interface IBankAccountRepository : IRepository<Models.Entities.BankAccounts>
    {
        void SubtractFromAccount(int AccId, decimal value);
        void AddToAccount(int AccId, decimal value);
        IEnumerable<Models.Entities.BankAccounts> GetAllByOwnerId(int id);
        bool BelongsToOwner(int accountId, int ownerId);
        bool IsNameExist(string viewModelAccountName);
        IEnumerable<Models.Entities.BankAccounts> GetAllIncludeOwner();
        IEnumerable<Models.Log.BankAccountLog> GetHistoryFor(int id);
    }
}
