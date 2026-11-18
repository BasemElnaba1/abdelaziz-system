using System;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.ViewModels.Contract;
using System.Collections.Generic;
using System.Threading.Tasks;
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
        Task<IReadOnlyList<Contract>> GetForMainReportAsync(
            int projectId,
            DateTime fromDate,
            DateTime toDate,
            CancellationToken cancellationToken = default, IReadOnlyCollection<int>? unitIds = null);
        Task<IReadOnlyList<ViewModels.Report.UnitFinancialContractQueryRow>>
            GetForUnitFinancialHistoryAsync(
                int unitId,
                CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ViewModels.Dashboard.DashboardContractExpiryRow>> GetDashboardExpiryAsync(
            DateTime asOfDate, CancellationToken cancellationToken = default);
        Task<int> CountActiveAsync(DateTime asOfDate, CancellationToken cancellationToken = default);
    }
}
