using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories.Interfaces;
using System.Collections.Generic;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Investment.Interfaces
{
using Investment = HossamFullAuth.Models.Entities.Investment;
    public interface IInvestmentRepository : IRepository<Investment>
    {
        IEnumerable<Investment> GetRecentInvestments();
        Investment GetIncludeAll(int id);
    }
}
