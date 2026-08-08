using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.EmailContractHistory.Interfaces;

namespace HossamFullAuth.Repositories.EmailContractHistory.Repository
{
using EmailContractHistory = HossamFullAuth.Models.Entities.EmailContractHistory;
using Tenant = HossamFullAuth.Models.Entities.Tenant;
    public class EmailContractHistoryRepository : Repository<Models.Entities.EmailContractHistory>,
        IEmailContractHistoryRepository
    {
        public EmailContractHistoryRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<Models.Entities.EmailContractHistory> GetRecentByContract(int id)
        {
            return entities.Include(l => l.Tenant).Where(l => !l.IsDeleted && l.ContractId == id).ToList();
        }

        public Models.Entities.EmailContractHistory GetIncludeTenant(int id)
        {
            return entities.Include(l => l.Tenant).FirstOrDefault(l => !l.IsDeleted && l.Id == id);
        }
    }
}
