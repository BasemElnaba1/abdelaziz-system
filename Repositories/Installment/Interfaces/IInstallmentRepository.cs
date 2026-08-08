using HossamFullAuth.Models.Entities;
using System.Collections.Generic;
using HossamFullAuth.Repositories.Interfaces;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Installment.Interfaces
{
using Installment = HossamFullAuth.Models.Entities.Installment;
    public interface IInstallmentRepository : IRepository<Installment>
    {
        IEnumerable<Installment> GetRecentInstallments();
        ICollection<Installment> GetAllByInvestment(int id);
        IEnumerable<Installment> GetAllInstallmentsToJson();
        Installment GetIncludeAll(int id);
    }
}
