using Microsoft.EntityFrameworkCore;
using System;
using HossamFullAuth.Models.Entities;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.TaxPayment.Interfaces;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.TaxPayment.Repository
{
using Owner = HossamFullAuth.Models.Entities.Owner;
using TaxPayment = HossamFullAuth.Models.Entities.TaxPayment;
    public class TaxPaymentRepository : Repository<TaxPayment>, ITaxPaymentRepository
    {
        public TaxPaymentRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<TaxPayment> GetRecentTaxesPayments()
        {
            return entities.Include(d => d.Owner).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();
        }




        public IEnumerable<TaxPayment> GetAllNotDeletedIncludeOwners()
        {
            return entities.Include(p => p.Owner).Where(ww => !ww.IsDeleted).ToList();
        }

        public TaxPayment GetByDate(DateTime to, DateTime from, int ownerId)
        {
            return entities.FirstOrDefault(p =>
                p.IsDeleted == false && p.OwnerId == ownerId && p.PaymentFormDate <= from &&
                p.PaymentToDate >= to);
        }

        public IEnumerable<TaxPayment> GetAllIncludeOwnersNotPay()
        {
            return entities.Include(l => l.Owner).Where(w => w.IsDeleted == false && w.IsPay == false).ToList()
                .OrderBy(c => c.PaymentFormDate);
        }

        public IEnumerable<TaxPayment> GetAllTaxPaymentsByOwner(int id)
        {
            return entities.Include(l => l.Owner).Where(w => !w.IsDeleted && w.OwnerId == id)
                .OrderBy(l => l.PaymentFormDate).ToList();
        }
    }
}
