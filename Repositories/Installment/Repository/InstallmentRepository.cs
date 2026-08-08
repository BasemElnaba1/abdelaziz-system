using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Installment.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Installment.Repository
{
using BankAccounts = HossamFullAuth.Models.Entities.BankAccounts;
using Installment = HossamFullAuth.Models.Entities.Installment;
using Investment = HossamFullAuth.Models.Entities.Investment;
using Owner = HossamFullAuth.Models.Entities.Owner;
    public class InstallmentRepository : Repository<Installment>, IInstallmentRepository
    {
        public InstallmentRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<Installment> GetRecentInstallments()
        {
            return entities.Include(d => d.BankAccounts).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();
        }

        public ICollection<Installment> GetAllByInvestment(int id)
        {
            return entities.Include(l => l.BankAccounts).Where(l => !l.IsDeleted && l.InvestmentId == id).ToList();
        }

        public IEnumerable<Installment> GetAllInstallmentsToJson()
        {
            return entities.Include(l => l.BankAccounts).Include(l => l.Investment).Include(l => l.Investment.Owner)
                .Include(l => l.BankAccounts.Owner).Where(l => !l.IsDeleted).ToList();
        }

        public Installment GetIncludeAll(int id)
        {
            return entities.Include(l => l.BankAccounts).Include(l => l.Investment)
                .Include(l => l.Investment.BankAccounts).Include(l => l.Investment.Owner)
                .Include(l => l.BankAccounts.Owner).FirstOrDefault(l => !l.IsDeleted && l.Id == id);
        }

    }
}
