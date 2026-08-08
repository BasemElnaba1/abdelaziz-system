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
using Owner = HossamFullAuth.Models.Entities.Owner;
    public class BankAccountRepository : Repository<BankAccounts>, IBankAccountRepository
    {
        public BankAccountRepository(DbContext context) : base(context)
        {
        }

        public void AddToAccount(int AccId, decimal value)
        {
            var acc = entities.FirstOrDefault(n => n.Id == AccId);
            acc.AccountValue = acc.AccountValue + value;
            _context.SaveChanges();
        }

        public IEnumerable<BankAccounts> GetAllByOwnerId(int id)
        {
            return entities.Include(o => o.Owner)
                .Where(w => !w.IsDeleted && w.Owner.IsDeleted == false && w.OwnerId == id).ToList();
        }

        public bool IsNameExist(string viewModelAccountName)
        {
            return entities.Any(l => l.IsDeleted == false && l.AccountName == viewModelAccountName);
        }

        public IEnumerable<BankAccounts> GetAllIncludeOwner()
        {
            return entities.Include(l => l.Owner).Where(l => !l.IsDeleted).OrderBy(l => l.OwnerId);
        }

        public IEnumerable<Models.Log.BankAccountLog> GetHistoryFor(int id)
        {
            // TODO: Implement BankAccountLog history once the account-history schema is defined.
            return new List<Models.Log.BankAccountLog>();
        }

        public void SubtractFromAccount(int AccId, decimal value)
        {
            var acc = entities.FirstOrDefault(n => n.Id == AccId);
            acc.AccountValue = acc.AccountValue - value;
            _context.SaveChanges();
        }
    }
}
