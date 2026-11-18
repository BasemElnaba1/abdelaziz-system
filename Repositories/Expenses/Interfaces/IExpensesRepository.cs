using HossamFullAuth.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HossamFullAuth.Repositories.Expenses.Interfaces
{
using Expenses = HossamFullAuth.Models.Entities.Expenses;
    public interface IExpensesRepository : IRepository<Models.Entities.Expenses>
    {
        IEnumerable<Models.Entities.Expenses> GetExpensesForContract(int? id);
        IEnumerable<Models.Entities.Expenses> GetExpensesForRequest(int? id);
        IEnumerable<Models.Entities.Expenses> GetExpensesToPay(DateTime Now, DateTime AddMonths);

        int CountActiveForContract(int supplierContractId);
        int CountActiveForRequest(int requestId);
        bool HasFinancialPostingHistoryForContract(int supplierContractId);
        bool HasFinancialPostingHistoryForRequest(int requestId);
        List<Models.Entities.Expenses> GetTrackedForContract(int supplierContractId);
        List<Models.Entities.Expenses> GetTrackedForRequest(int requestId);
        Models.Entities.Expenses? GetIncludingDeletedForOperation(int expenseId);
        bool HasOtherPendingForRequest(int requestId, int excludedExpenseId);
        void RemoveRange(IEnumerable<Models.Entities.Expenses> expenses);

        Models.Entities.Expenses GetExpensesToClear(int id);

        void SoftDeleteForContract(int? id);
        void SoftDeleteForRequest(int? id);

        IEnumerable<Models.Entities.Expenses> RBySupplier(ViewModels.Expenses.CreateExpensesReportViewModel model);

        IEnumerable<Models.Entities.Expenses> GetContractExpensesForProject(ViewModels.Expenses.CreateProjectExpensesReportViewModel model);
        
        IEnumerable<Models.Entities.Expenses> GetRequestExpensesForProject(ViewModels.Expenses.CreateProjectExpensesReportViewModel model);

        IEnumerable<Models.Entities.Expenses> GetExpensesForUnit(ViewModels.Expenses.CreateProjectExpensesReportViewModel model);
        IEnumerable<Models.Entities.Expenses> GetRefundMoneyExpensesForUnit(ViewModels.Expenses.CreateProjectExpensesReportViewModel model);
        IEnumerable<Models.Entities.Expenses> GetExpensesWithoutRefundMoneyForUnit(ViewModels.Expenses.CreateProjectExpensesReportViewModel model);


        IEnumerable<Models.Entities.Expenses> GetExpensesForSupplier(ViewModels.Expenses.CreateSupplierExpensesReportViewModel model);

        IEnumerable<Models.Entities.Expenses> DebitsReport(ViewModels.Expenses.CreateDebitsReportViewModel model);
        Task<IReadOnlyList<Models.Entities.Expenses>> GetClearedUnitExpensesForMainReportAsync(
            int projectId,
            DateTime fromDate,
            DateTime toDate,
            CancellationToken cancellationToken = default, IReadOnlyCollection<int>? unitIds = null);
        Task<IReadOnlyList<ViewModels.Report.UnitFinancialExpenseQueryRow>>
            GetForUnitFinancialHistoryAsync(
                int unitId,
                CancellationToken cancellationToken = default);
        IReadOnlyList<ViewModels.Expenses.ProjectExpenseAmountRow> GetProjectExpenseAmounts(
            ViewModels.Expenses.CreateProjectExpensesReportViewModel model);
        Task<IReadOnlyList<ViewModels.Dashboard.DashboardUpcomingExpenseRow>> GetDashboardUpcomingAsync(
            DateTime asOfDate, CancellationToken cancellationToken = default);
        Task<ViewModels.Dashboard.DashboardExpenseSummaryRow> GetDashboardSummaryAsync(
            DateTime currentMonthFrom,
            DateTime currentMonthTo,
            CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ViewModels.Dashboard.DashboardExpenseAmountRow>> GetDashboardTrendAsync(
            DateTime fromInclusive,
            DateTime toExclusive,
            CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ViewModels.Dashboard.DashboardRecentExpenseRow>> GetDashboardRecentAsync(
            int count,
            CancellationToken cancellationToken = default);
    }
}
