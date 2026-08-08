using HossamFullAuth.Models.Entities;
using System.Collections.Generic;
using HossamFullAuth.Repositories.Interfaces;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.CaseContract.Interfaces
{
using CaseContract = HossamFullAuth.Models.Entities.CaseContract;
using CloseContract = HossamFullAuth.Models.Entities.CloseContract;
    public interface ICaseContractRepository : IRepository<CaseContract>
    {
        IEnumerable<CaseContract> GetRecentCaseContract();
        CaseContract GetByContractId(int id);
    }
}
