using System;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.ViewModels.Contract;
using System.Collections.Generic;
using HossamFullAuth.Repositories.Interfaces;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Contract.Interfaces
{
using Contract = HossamFullAuth.Models.Entities.Contract;
using Tenant = HossamFullAuth.Models.Entities.Tenant;
using Termination = HossamFullAuth.Models.Entities.Termination;
using Unit = HossamFullAuth.Models.Entities.Unit;
    public interface IContractRepository : IRepository<Contract>
    {
        IEnumerable<Contract> GetRecentContract();
        IEnumerable<Contract> GetAllContract();
        IEnumerable<CustomizeViewContractViewModel> SearchByUnit(int unit, string status);
        IEnumerable<CustomizeViewContractViewModel> SearchByTenant(int tenant, string status);
        IEnumerable<CustomizeViewContractViewModel> SearchByTenantAndUnit(int tenant, int unit, string status);
        IEnumerable<CustomizeViewContractViewModel> SearchByTawtheeqNo(string tawtheeqNo, string status);
        void Terminate(Termination termination);
        int GetByDeposit(int id);
        Contract GetContractIncludePayments(int closeContractId);
        Contract GetContractIncludeDepositAndTenantAndUnitAndPaymentsAndProjectOfUnitAndTenantIdentification(int id);
        IEnumerable<CustomizeViewContractViewModel> GetAllContractsWillClose(DateTime now, DateTime addMonths);
        Contract GetLast();
        IEnumerable<Contract> GetAllExpContract();
        IEnumerable<Contract> GetAllRenewedContract(DateTime month, int projectId);

        IEnumerable<Contract> GetAllContractsWillCloseByProjectId(DateTime now, DateTime dateTime, int projectId);
        IEnumerable<Contract> GetLastTwoContract(int itemUnitId);
    }
}
