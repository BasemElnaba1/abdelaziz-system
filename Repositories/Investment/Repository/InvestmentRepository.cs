using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Investment.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Investment.Repository
{
using BankAccounts = HossamFullAuth.Models.Entities.BankAccounts;
using Investment = HossamFullAuth.Models.Entities.Investment;
using Owner = HossamFullAuth.Models.Entities.Owner;
    public class InvestmentRepository : Repository<Investment>, IInvestmentRepository
    {
        public InvestmentRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<Investment> GetRecentInvestments()
        {
            return entities.Include(d => d.Owner).Include(d => d.BankAccounts).Where(w => !w.IsDeleted)
                .OrderBy(o => o.CreateDate).ToList();
        }

        public Investment GetIncludeAll(int id)
        {
            return entities.Include(l => l.Owner).Include(l => l.BankAccounts)
                .FirstOrDefault(l => !l.IsDeleted && l.Id == id);
        }
    }
}
