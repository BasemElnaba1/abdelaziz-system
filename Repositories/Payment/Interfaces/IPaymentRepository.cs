using HossamFullAuth.Models.Entities;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Payment.Interfaces
{
using Contract = HossamFullAuth.Models.Entities.Contract;
using Payment = HossamFullAuth.Models.Entities.Payment;
    public interface IPaymentRepository : IRepository<Payment>
    {
        IEnumerable<Payment> GetRecentPaymentPayments();
        ICollection<Payment> GetByContractId(int id);
        IEnumerable<CustomizeViewContractViewModel> FindPayment(Expression<Func<Payment, bool>> predicate);

        //bool IsExist(string name);
        IEnumerable<Payment> GetAllPendingAndBouncePaymnets();
        Payment GetPaymnetIncludeAll(int id);
        IEnumerable<Payment> GetAllPaymentsIncludeAllDetails();
        IEnumerable<Payment> GetAllPendingToToday();
        IEnumerable<Payment> GetAllPaymentsInDate(int month, int nowMonth,int ProjectId);

        IEnumerable<Payment> GetInRange(int id, DateTime from, DateTime to);
        ICollection<Payment> GetByContractIdRentPaymnet(int contractId);
        IEnumerable<Payment> GetAllPaymentsInFullDate(DateTime startDate, DateTime endDate, int projectId);
        Task<IReadOnlyList<Payment>> GetReceivedPaymentsForProjectsAsync(IReadOnlyCollection<int> projectIds);
        Task<IReadOnlyList<ViewModels.Report.MainReportPaymentQueryRow>> GetMainReportCandidatesAsync(
            int projectId,
            CancellationToken cancellationToken = default, IReadOnlyCollection<int>? unitIds = null);
        Task<IReadOnlyList<ViewModels.Report.UnitFinancialPaymentQueryRow>>
            GetForUnitFinancialHistoryAsync(
                IReadOnlyCollection<int> contractIds,
                CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ViewModels.Dashboard.DashboardRevenueCandidateRow>>
            GetDashboardRevenueCandidatesAsync(
                DateTime fromInclusive,
                DateTime toExclusive,
                CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ViewModels.Dashboard.DashboardRecentPaymentRow>>
            GetDashboardRecentActivityAsync(int count, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ViewModels.Owner.OwnerIncomePaymentQueryRow>> GetOwnerIncomePaymentCandidatesAsync(
            string applicationUserId,
            int? projectId = null,
            CancellationToken cancellationToken = default);
        Task<IReadOnlyDictionary<int, PaymentScheduleFinancialEvidence>>
            GetScheduleFinancialEvidenceAsync(
                IReadOnlyCollection<int> paymentIds,
                CancellationToken cancellationToken = default);
    }

    public sealed record PaymentScheduleFinancialEvidence(
        int PaymentId,
        bool HasSettlementJournal,
        bool HasReconciliationExecution,
        bool HasReconciliationCase);
}
