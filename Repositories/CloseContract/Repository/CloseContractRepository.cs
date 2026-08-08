using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.CloseContract.Interfaces;
using System.Collections.Generic;
using System.Linq;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.CloseContract.Repository
{
using CloseContract = HossamFullAuth.Models.Entities.CloseContract;
using Contract = HossamFullAuth.Models.Entities.Contract;
    public class CloseContractRepository : Repository<CloseContract>, ICloseContractRepository
    {
        public CloseContractRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<CloseContract> GetRecentCloseContract()
        {
            return entities.Include(d => d.Contract).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();

        }

        public CloseContract GetByContractId(int id)
        {
            return entities.FirstOrDefault(c => c.IsDeleted == false && c.ContractId == id);
        }
    }
}
