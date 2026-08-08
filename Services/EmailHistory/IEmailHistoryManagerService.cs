using System.Collections.Generic;
using HossamFullAuth.ViewModels.Contract;

namespace HossamFullAuth.Services.EmailHistory
{
    public interface IEmailHistoryManagerService
    {
        void Add(int contractId, string title,string body, int contractTenantId);
        IEnumerable<ContractMailHistoryViewModel> GetListByContractId(int id);
        ContractMailHistoryViewModel Get(int id);
    }
}
