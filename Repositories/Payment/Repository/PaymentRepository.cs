using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.ViewModels.Contract;
using System;
using System.Collections.Generic;
using System.Linq;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Core;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Payment.Interfaces;
using System.Linq.Expressions;

// ReSharper disable once CheckNamespace
namespace HossamFullAuth.Repositories.Payment.Repository
{
using Cash = HossamFullAuth.Models.Entities.Cash;
using Cheque = HossamFullAuth.Models.Entities.Cheque;
using Contract = HossamFullAuth.Models.Entities.Contract;
using Deposit = HossamFullAuth.Models.Entities.Deposit;
using Owner = HossamFullAuth.Models.Entities.Owner;
using Payment = HossamFullAuth.Models.Entities.Payment;
using Project = HossamFullAuth.Models.Entities.Project;
using Tenant = HossamFullAuth.Models.Entities.Tenant;
using Transfer = HossamFullAuth.Models.Entities.Transfer;
using Unit = HossamFullAuth.Models.Entities.Unit;
    public class PaymentRepository : Repository<Payment>, IPaymentRepository
    {
        public PaymentRepository(DbContext context) : base(context)
        {
        }

        public IEnumerable<Payment> GetAllPaymentsInDate(int month, int nowMonth, int ProjectId)
        {
            var cutoff = DateTime.Today.AddMonths(1);
            return entities.AsNoTracking().Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .Where(p => p.IsDeleted == false && p.Contract.Unit.ProjectId == ProjectId &&
                            p.Date <= cutoff)
                //&& ((p.State == State.BouncePayment) ||
                //             (p.Date.Month <= nowMonth &&
                //              p.Date.Month >= month)))
                .ToList();
        }

        public IEnumerable<Payment> GetInRange(int id, DateTime from, DateTime to)
        {
            return entities.AsNoTracking().Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .Where(p => p.IsDeleted == false && p.Type == PaymentType.VatPayment &&
                            p.Contract.Unit.Project.OwnerId == id && p.Date <= to &&
                            p.Date >= from)
                .ToList();
        }

        public ICollection<Payment> GetByContractIdRentPaymnet(int contractId)
        {
            return entities.Where(w => !w.IsDeleted && w.ContractId == contractId && w.Type == PaymentType.RentPayment)
                .OrderBy(l => l.Date)
                .ToList();
        }

        public IEnumerable<Payment> GetAllPaymentsInFullDate(DateTime startDate, DateTime endDate, int projectId)
        {
            var from = startDate.Date;
            var to = endDate.Date;
            return entities.AsNoTracking().Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .Include(e => e.Cash).Include(e => e.Chqeue)
                .Include(e => e.Transfer)
                .Where(p => !p.IsDeleted &&
                            (p.Type == PaymentType.RentPayment &&
                             p.Contract.Unit.ProjectId == projectId
                             || p.Date >= from && p.Date <= to
                             || p.TypeOfPayment == TypeOfPayment.Cash
                             && p.Cash != null
                             && p.Cash.DateInsideAccount != null
                             && p.Cash.DateInsideAccount >= from
                             && p.Cash.DateInsideAccount <= to
                             || p.TypeOfPayment == TypeOfPayment.BankTransfer
                             && p.Transfer != null
                             && p.Transfer.DateOfCollect != null
                             && p.Transfer.DateOfCollect >= from
                             && p.Transfer.DateOfCollect <= to
                             || p.TypeOfPayment == TypeOfPayment.Cheque
                             && p.Chqeue != null
                             && p.Chqeue.DateInsideAccount != null
                             && p.Chqeue.DateInsideAccount >= from
                             && p.Chqeue.DateInsideAccount <= to))
                .OrderBy(payment => payment.CreateDate)
                .ToList();
        }

        public IEnumerable<CustomizeViewContractViewModel> FindPayment(
            Expression<Func<Payment, bool>> predicate)
        {
            CustomizeViewContractViewModelCompare equalityComparer = new CustomizeViewContractViewModelCompare();
            return entities.AsNoTracking().Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .Where(predicate).OrderBy(o => o.CreateDate)
                .ToList()
                .Select(c => c.Contract.CustomizeContractModelToViewModel("")).Distinct(equalityComparer).ToList();
            //.Select(
            //c => new CustomizeViewContractViewModel()
            //{
            //    ContractId = c.ContractId,
            //    ContractState = c.Contract.ContractState,
            //    DepositType = c.Contract.Deposit.DepositType,
            //    EndDate = c.Contract.EndDate,
            //    NoOfPayments = c.Contract.NoOfPayments,
            //    TypeOfPayment = c.Contract.TypeOfPayment,
            //    StartDate = c.Contract.StartDate,
            //    Status = "",
            //    TawtheeqNo = c.Contract.TawtheeqNo,
            //    TenantId = c.Contract.TenantId,
            //    TenantName = c.Contract.Tenant.FirstName + " " + c.Contract.Tenant.LastName,
            //    UnitId = c.Contract.UnitId,
            //    UnitName = c.Contract.Unit.Name
            //}
            //).ToList();
        }

        public IEnumerable<Payment> GetAllPendingAndBouncePaymnets()
        {
            var today = DateTime.Today;
            return entities.AsNoTracking().Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .Where(p => p.IsDeleted == false && (p.State == State.BouncePayment ||
                                                     p.State == State.PendingPayment && p.Date <
                                                      today))
                .ToList();
        }

        public Payment GetPaymnetIncludeAll(int id)
        {
            return entities.Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant).Include(e => e.Contract.Tenant.TenantIdentifications)
                .Include(e => e.Contract.Deposit).Include(e => e.Chqeue)
                .Include(e => e.Cash)
                .Include(e => e.Transfer)
                .FirstOrDefault(p => p.IsDeleted == false && p.Id == id);

        }

        public IEnumerable<Payment> GetAllPaymentsIncludeAllDetails()
        {
            return entities.AsNoTracking().Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).ThenInclude(project => project.BankAccounts)
                .Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .Include(e => e.Chqeue)
                .Include(e => e.Cash)
                .Include(e => e.Transfer)
                .Where(p => !p.IsDeleted)
                .ToList();
        }

        public IEnumerable<Payment> GetAllPendingToToday()
        {
            var today = DateTime.Today;
            return entities.AsNoTracking().Include(e => e.Contract).Include(e => e.Contract.Unit)
                .Include(r => r.Contract.Unit.Project).Include(r => r.Contract.Unit.Project.Owner)
                .Include(e => e.Contract.Tenant)
                .Include(e => e.Contract.Deposit)
                .Where(p => p.IsDeleted ==
                            false && p.State == State.PendingPayment &&
                            p.Date <= today)
                .ToList();
        }


        public ICollection<Payment> GetByContractId(int id)
        {
            return entities
                .Include(w => w.Chqeue)
                .Include(w => w.Cash)
                .Include(w => w.Transfer)
                .Where(w => !w.IsDeleted && w.ContractId == id)
                .ToList();
        }

        public IEnumerable<Payment> GetRecentPaymentPayments()
        {
            return entities.Include(d => d.Contract).Where(w => !w.IsDeleted).OrderBy(o => o.CreateDate).ToList();
        }

        public async Task<IReadOnlyList<Payment>> GetReceivedPaymentsForProjectsAsync(
            IReadOnlyCollection<int> projectIds) => await entities
            .AsNoTracking()
            .Include(payment => payment.Contract)
                .ThenInclude(contract => contract.Unit)
                    .ThenInclude(unit => unit.Project)
            .Include(payment => payment.Contract)
                .ThenInclude(contract => contract.Tenant)
            .Where(payment => !payment.IsDeleted
                              && payment.State == State.ClearPayment
                              && !payment.Contract.IsDeleted
                              && !payment.Contract.Unit.IsDeleted
                              && !payment.Contract.Unit.Project.IsDeleted
                              && projectIds.Contains(payment.Contract.Unit.ProjectId))
            .ToListAsync();

        public async Task<IReadOnlyList<ViewModels.Report.MainReportPaymentQueryRow>> GetMainReportCandidatesAsync(
            int projectId,
            CancellationToken cancellationToken = default, IReadOnlyCollection<int>? unitIds = null) => await entities
            .AsNoTracking()
            .Where(payment => unitIds == null || unitIds.Contains(payment.Contract.UnitId))
                .Where(payment => !payment.IsDeleted
                              && payment.Type == PaymentType.RentPayment
                              && !payment.Contract.IsDeleted
                              && !payment.Contract.Unit.IsDeleted
                              && payment.Contract.Unit.ProjectId == projectId)
            .Select(payment => new ViewModels.Report.MainReportPaymentQueryRow(
                payment.Id,
                payment.Contract.UnitId,
                payment.Amount,
                payment.Date,
                payment.ObligationPeriodStart,
                payment.ObligationPeriodEnd))
            .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<ViewModels.Report.UnitFinancialPaymentQueryRow>>
            GetForUnitFinancialHistoryAsync(
                IReadOnlyCollection<int> contractIds,
                CancellationToken cancellationToken = default) => await entities.AsNoTracking()
            .Where(payment => !payment.IsDeleted
                              && payment.Type == PaymentType.RentPayment
                              && contractIds.Contains(payment.ContractId)
                              && !payment.Contract.IsDeleted
                              && !payment.Contract.Tenant.IsDeleted)
            .OrderBy(payment => payment.Date)
            .ThenBy(payment => payment.Id)
            .Select(payment => new ViewModels.Report.UnitFinancialPaymentQueryRow(
                payment.Id,
                payment.ContractId,
                payment.Date,
                payment.Amount,
                payment.TypeOfPayment,
                payment.Contract.Tenant.FirstName + " " + payment.Contract.Tenant.LastName,
                payment.Contract.StartDate,
                payment.Contract.EndDate,
                payment.Contract.ContractAmount,
                payment.ObligationPeriodStart,
                payment.ObligationPeriodEnd))
            .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<ViewModels.Dashboard.DashboardRevenueCandidateRow>>
            GetDashboardRevenueCandidatesAsync(
                DateTime fromInclusive,
                DateTime toExclusive,
                CancellationToken cancellationToken = default) => await entities.AsNoTracking()
            .Where(payment => !payment.IsDeleted
                              && (payment.TypeOfPayment == TypeOfPayment.Cash
                                  && payment.Cash != null
                                  && payment.Cash.ReceivedDate >= fromInclusive
                                  && payment.Cash.ReceivedDate < toExclusive
                                  || payment.TypeOfPayment == TypeOfPayment.BankTransfer
                                  && payment.Transfer != null
                                  && payment.Transfer.DateOfCollect.HasValue
                                  && payment.Transfer.DateOfCollect.Value >= fromInclusive
                                  && payment.Transfer.DateOfCollect.Value < toExclusive
                                  || payment.TypeOfPayment == TypeOfPayment.Cheque
                                  && payment.Chqeue != null
                                  && payment.Chqeue.DateOfCollect.HasValue
                                  && payment.Chqeue.DateOfCollect.Value >= fromInclusive
                                  && payment.Chqeue.DateOfCollect.Value < toExclusive))
            .Select(payment => new ViewModels.Dashboard.DashboardRevenueCandidateRow(
                payment.Id,
                payment.Amount))
            .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<ViewModels.Dashboard.DashboardRecentPaymentRow>>
            GetDashboardRecentActivityAsync(
                int count,
                CancellationToken cancellationToken = default) => await entities.AsNoTracking()
            .Where(payment => !payment.IsDeleted
                              && !payment.Contract.IsDeleted
                              && !payment.Contract.Unit.IsDeleted
                              && !payment.Contract.Unit.Project.IsDeleted
                              && !payment.Contract.Tenant.IsDeleted)
            .OrderByDescending(payment => payment.Date)
            .ThenByDescending(payment => payment.Id)
            .Take(count)
            .Select(payment => new ViewModels.Dashboard.DashboardRecentPaymentRow(
                payment.Id,
                payment.Contract.Unit.Project.Name,
                payment.Contract.Unit.Name,
                payment.Contract.Tenant.FirstName + " " + payment.Contract.Tenant.LastName,
                payment.Type,
                payment.TypeOfPayment,
                payment.State,
                payment.Date,
                payment.Amount,
                payment.CashId.HasValue || payment.TransferId.HasValue || payment.ChqeueId.HasValue))
            .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<ViewModels.Owner.OwnerIncomePaymentQueryRow>>
            GetOwnerIncomePaymentCandidatesAsync(
                string applicationUserId,
                int? projectId = null,
                CancellationToken cancellationToken = default) => await entities.AsNoTracking()
            .Where(payment => !payment.IsDeleted
                              && !payment.Contract.IsDeleted
                              && !payment.Contract.Unit.IsDeleted
                              && !payment.Contract.Unit.Project.IsDeleted
                              && (!projectId.HasValue
                                  || payment.Contract.Unit.ProjectId == projectId.Value)
                              && payment.Contract.Unit.Project.ProjectOwners.Any(ownership =>
                                  !ownership.Owner.IsDeleted
                                  && ownership.Owner.PortalAccessEnabled
                                  && ownership.Owner.ApplicationUserId == applicationUserId
                                  && ownership.Owner.ApplicationUser != null
                                  && ownership.Owner.ApplicationUser.EmailConfirmed
                                  && ownership.Owner.ApplicationUser.LockoutEnd == null))
            .Select(payment => new ViewModels.Owner.OwnerIncomePaymentQueryRow(
                payment.Id,
                payment.Contract.Unit.ProjectId,
                payment.Contract.Unit.Project.Name,
                payment.Contract.Unit.Name,
                payment.Contract.Tenant.FirstName + " " + payment.Contract.Tenant.LastName,
                payment.Date,
                payment.Amount,
                payment.Contract.Unit.Project.ProjectOwners
                    .Where(ownership => !ownership.Owner.IsDeleted
                                        && ownership.Owner.PortalAccessEnabled
                                        && ownership.Owner.ApplicationUserId == applicationUserId
                                        && ownership.Owner.ApplicationUser != null
                                        && ownership.Owner.ApplicationUser.EmailConfirmed
                                        && ownership.Owner.ApplicationUser.LockoutEnd == null)
                    .Select(ownership => ownership.OwnershipPercentage)
                    .Single()))
            .ToListAsync(cancellationToken);

        public async Task<IReadOnlyDictionary<int, PaymentScheduleFinancialEvidence>>
            GetScheduleFinancialEvidenceAsync(
                IReadOnlyCollection<int> paymentIds,
                CancellationToken cancellationToken = default)
        {
            var ids = paymentIds.Distinct().ToArray();
            if (ids.Length == 0)
                return new Dictionary<int, PaymentScheduleFinancialEvidence>();

            var journalPaymentIds = await _context.Set<Models.Entities.ChequeSettlementJournal>()
                .AsNoTracking()
                .Where(journal => !journal.IsDeleted && ids.Contains(journal.PaymentId))
                .Select(journal => journal.PaymentId)
                .Distinct()
                .ToListAsync(cancellationToken);
            var executionPaymentIds = await _context.Set<FinancialReconciliationExecution>()
                .AsNoTracking()
                .Where(execution => !execution.IsDeleted && ids.Contains(execution.PaymentId))
                .Select(execution => execution.PaymentId)
                .Distinct()
                .ToListAsync(cancellationToken);
            var casePaymentIds = await _context.Set<FinancialReconciliationCase>()
                .AsNoTracking()
                .Where(reconciliationCase => !reconciliationCase.IsDeleted
                                             && ids.Contains(reconciliationCase.PaymentId))
                .Select(reconciliationCase => reconciliationCase.PaymentId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var journalSet = journalPaymentIds.ToHashSet();
            var executionSet = executionPaymentIds.ToHashSet();
            var caseSet = casePaymentIds.ToHashSet();
            return ids.ToDictionary(
                paymentId => paymentId,
                paymentId => new PaymentScheduleFinancialEvidence(
                    paymentId,
                    journalSet.Contains(paymentId),
                    executionSet.Contains(paymentId),
                    caseSet.Contains(paymentId)));
        }

        //public bool IsExist(string name)
        //{
        //    return entities.Any(a => a. == name && a.IsDeleted == false);
        //}
    }
}
