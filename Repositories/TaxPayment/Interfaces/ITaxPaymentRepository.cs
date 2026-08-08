using System;
using HossamFullAuth.Models.Entities;
using System.Collections.Generic;
using HossamFullAuth.Repositories.Interfaces;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.TaxPayment.Interfaces
{
using TaxPayment = HossamFullAuth.Models.Entities.TaxPayment;
    public interface ITaxPaymentRepository : IRepository<TaxPayment>
    {
        IEnumerable<TaxPayment> GetRecentTaxesPayments();
        IEnumerable<TaxPayment> GetAllNotDeletedIncludeOwners();
        TaxPayment GetByDate(DateTime to, DateTime from, int ownerId);
        IEnumerable<TaxPayment> GetAllIncludeOwnersNotPay();
        IEnumerable<TaxPayment> GetAllTaxPaymentsByOwner(int id);
    }
}
