using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.CaseContract.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.CaseContract.Repository
{
using CaseContract = HossamFullAuth.Models.Entities.CaseContract;
using Contract = HossamFullAuth.Models.Entities.Contract;
    public class CaseContractRepository : Repository<CaseContract>, ICaseContractRepository
    {
        public CaseContractRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<CaseContract> GetRecentCaseContract()
        {
            return entities.Include(d => d.Contract).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();

        }

        public CaseContract GetByContractId(int id)
        {
            return entities.FirstOrDefault(c => c.IsDeleted == false && c.ContractId == id);
        }
    }
}
