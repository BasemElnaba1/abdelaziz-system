using System.Collections.Generic;
using HossamFullAuth.Repositories.Interfaces;

namespace HossamFullAuth.Repositories.EmailContractHistory.Interfaces
{
using Contract = HossamFullAuth.Models.Entities.Contract;
using EmailContractHistory = HossamFullAuth.Models.Entities.EmailContractHistory;
    public interface IEmailContractHistoryRepository : IRepository<Models.Entities.EmailContractHistory>
    {
        IEnumerable<Models.Entities.EmailContractHistory> GetRecentByContract(int id);
        Models.Entities.EmailContractHistory GetIncludeTenant(int id);
    }
}
