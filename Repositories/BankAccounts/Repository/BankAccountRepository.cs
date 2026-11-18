using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.BankAccounts.Interfaces;

namespace HossamFullAuth.Repositories.BankAccounts.Repository
{
using BankAccounts = HossamFullAuth.Models.Entities.BankAccounts;
using Project = HossamFullAuth.Models.Entities.Project;
    public class BankAccountRepository : Repository<BankAccounts>, IBankAccountRepository
    {
        public BankAccountRepository(DbContext context) : base(context)
        {
        }

        public BankAccounts? GetIncludingDeleted(int accountId) =>
            entities.FirstOrDefault(account => account.Id == accountId);

        public bool IsAllowedForProject(int accountId, int projectId)
            => entities.Any(account => account.Id == accountId && !account.IsDeleted)
               && _context.Set<Project>().Any(project => project.Id == projectId
                   && !project.IsDeleted && project.BankAccountsId == accountId);

        public bool IsActive(int accountId) =>
            entities.Any(account => account.Id == accountId && !account.IsDeleted);

        public bool IsNameExist(string viewModelAccountName)
        {
            return entities.Any(l => l.IsDeleted == false && l.AccountName == viewModelAccountName);
        }

        public bool IsNameExist(string accountName, int excludingAccountId) =>
            entities.Any(item => !item.IsDeleted
                                 && item.Id != excludingAccountId
                                 && item.AccountName == accountName);

    }
}
