using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Data;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Contract;

namespace HossamFullAuth.Services.EmailHistory
{
    public class EmailHistoryManagerService : IEmailHistoryManagerService
    {
        private readonly IUnitOfWork _unitOfWork;

        public EmailHistoryManagerService()
        {
            _unitOfWork = new UnitOfWork(new AppDbContext(AppDbContext.Options));
        }

        public void Add(int contractId,string title, string body, int contractTenantId)
        {
            _unitOfWork.EmailContractHistoryRepository.Add(new EmailContractHistory()
            {
                Id = 0,
                ContractId = contractId,
                Mail = body,
                TenantId = contractTenantId,
                Title = title
            });
            _unitOfWork.CommitChanges();
        }

        public IEnumerable<ContractMailHistoryViewModel> GetListByContractId(int id)
        {
            return _unitOfWork.EmailContractHistoryRepository.GetRecentByContract(id)
                ?.Select(l => l.ContractMailHistoryModelToViewModel()).ToList();
        }

        public ContractMailHistoryViewModel Get(int id)
        {
            return _unitOfWork.EmailContractHistoryRepository.GetIncludeTenant(id)
                ?.ContractMailHistoryModelToViewModel();
        }
    }
}
