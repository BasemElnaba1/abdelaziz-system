using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Repositories.Interfaces;

namespace HossamFullAuth.Repositories.BankAccounts.Interfaces
{
using BankAccounts = HossamFullAuth.Models.Entities.BankAccounts;
    public interface IBankAccountRepository : IRepository<Models.Entities.BankAccounts>
    {
        Models.Entities.BankAccounts? GetIncludingDeleted(int accountId);
        bool IsAllowedForProject(int accountId, int projectId);
        bool IsActive(int accountId);
        bool IsNameExist(string viewModelAccountName);
        bool IsNameExist(string accountName, int excludingAccountId);
    }
}
