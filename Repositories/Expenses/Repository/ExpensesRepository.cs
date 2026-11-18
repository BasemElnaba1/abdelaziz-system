using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.Repositories;
using HossamFullAuth.Repositories.Expenses.Interfaces;
using HossamFullAuth.Models.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace HossamFullAuth.Repositories.Expenses.Repository
{
using BankAccounts = HossamFullAuth.Models.Entities.BankAccounts;
using Expenses = HossamFullAuth.Models.Entities.Expenses;
using Project = HossamFullAuth.Models.Entities.Project;
using Request = HossamFullAuth.Models.Entities.Request;
using Supplier = HossamFullAuth.Models.Entities.Supplier;
using SupplierContract = HossamFullAuth.Models.Entities.SupplierContract;
using TypeOfService = HossamFullAuth.Models.Entities.TypeOfService;
using Unit = HossamFullAuth.Models.Entities.Unit;
    public class ExpensesRepository : Repository<Models.Entities.Expenses>, IExpensesRepository
    {
        public ExpensesRepository(DbContext context) : base(context)
        {
        }

        public void SoftDeleteForContract(int? id)
        {
            var postings = _context.Set<BankAccountTransaction>();
            var list = entities.Where(n => n.SupplierContractId == id
                                           && !n.IsDeleted
                                           && !n.IsDone
                                           && !postings.Any(posting => posting.ExpenseId == n.Id
                                               && (posting.TransactionType == BankAccountTransactionType.ExpensePayment
                                                   || posting.TransactionType == BankAccountTransactionType.ExpenseReversal)))
                .ToList();
            foreach (var item in list)
            {
                item.IsDeleted = true;
                item.UpdatedDate = DateTime.Now;
            }
        }

        public void SoftDeleteForRequest(int? id)
        {
            var postings = _context.Set<BankAccountTransaction>();
            var list = entities.Where(n => n.RequestId == id
                                           && !n.IsDeleted
                                           && !n.IsDone
                                           && !postings.Any(posting => posting.ExpenseId == n.Id
                                               && (posting.TransactionType == BankAccountTransactionType.ExpensePayment
                                                   || posting.TransactionType == BankAccountTransactionType.ExpenseReversal)))
                .ToList();
            foreach (var item in list)
            {
                item.IsDeleted = true;
                item.UpdatedDate = DateTime.Now;
            }
        }

        public IEnumerable<Models.Entities.Expenses> GetExpensesForContract(int? id)
        {
            return entities.AsNoTracking().Include(n => n.SupplierContract)
                .Where(n => !n.IsDeleted && n.SupplierContractId == id);
        }

        public IEnumerable<Models.Entities.Expenses> GetExpensesForRequest(int? id)
        {
            return entities.AsNoTracking().Include(n => n.Request)
                .Where(n => !n.IsDeleted && n.RequestId == id);
        }

        public int CountActiveForContract(int supplierContractId) =>
            entities.Count(expense => !expense.IsDeleted
                                      && expense.SupplierContractId == supplierContractId);

        public int CountActiveForRequest(int requestId) =>
            entities.Count(expense => !expense.IsDeleted && expense.RequestId == requestId);

        public bool HasFinancialPostingHistoryForContract(int supplierContractId) =>
            _context.Set<BankAccountTransaction>().Any(posting =>
                posting.ExpenseId.HasValue
                && (posting.TransactionType == BankAccountTransactionType.ExpensePayment
                    || posting.TransactionType == BankAccountTransactionType.ExpenseReversal)
                && posting.Expense!.SupplierContractId == supplierContractId);

        public bool HasFinancialPostingHistoryForRequest(int requestId) =>
            _context.Set<BankAccountTransaction>().Any(posting =>
                posting.ExpenseId.HasValue
                && (posting.TransactionType == BankAccountTransactionType.ExpensePayment
                    || posting.TransactionType == BankAccountTransactionType.ExpenseReversal)
                && posting.Expense!.RequestId == requestId);

        public List<Models.Entities.Expenses> GetTrackedForContract(int supplierContractId) =>
            entities.Where(expense => !expense.IsDeleted
                                      && expense.SupplierContractId == supplierContractId)
                .OrderBy(expense => expense.Id)
                .ToList();

        public List<Models.Entities.Expenses> GetTrackedForRequest(int requestId) =>
            entities.Where(expense => !expense.IsDeleted && expense.RequestId == requestId)
                .OrderBy(expense => expense.Id)
                .ToList();

        public Models.Entities.Expenses? GetIncludingDeletedForOperation(int expenseId) => entities
            .Include(expense => expense.Request)
            .Include(expense => expense.SupplierContract)
            .SingleOrDefault(expense => expense.Id == expenseId);

        public bool HasOtherPendingForRequest(int requestId, int excludedExpenseId) =>
            entities.Any(expense => !expense.IsDeleted
                                    && expense.RequestId == requestId
                                    && expense.Id != excludedExpenseId
                                    && !expense.IsDone);

        public void RemoveRange(IEnumerable<Models.Entities.Expenses> expenses) =>
            entities.RemoveRange(expenses);

        public IEnumerable<Models.Entities.Expenses> RBySupplier(CreateExpensesReportViewModel model)
        {
            var fromDate = model.FromDate.Date;
            var toDateExclusive = GetExclusiveUpperBound(model.ToDate);
            Expression<Func<Models.Entities.Expenses, bool>> supplierFilter;
            Expression<Func<Models.Entities.Expenses, bool>> projectFilter;
            Expression<Func<Models.Entities.Expenses, bool>> unitFilter;
            Expression<Func<Models.Entities.Expenses, bool>> stateFilter;
            Expression<Func<Models.Entities.Expenses, bool>> AccountFilter;
            Expression<Func<Models.Entities.Expenses, bool>> dateFilter =
                n => n.Date >= fromDate && n.Date < toDateExclusive;


            switch (model.SupplierId)
            {
                case 0:
                    supplierFilter = n => true;
                    break;
                default:
                    supplierFilter = n => n.SupplierContract.SupplierId == model.SupplierId || n.Request.SupplierId == model.SupplierId;
                    break;
            }
            switch (model.Account)
            {
                case 0:
                    AccountFilter = n => true;
                    break;
                default:
                    AccountFilter = n => n.BankAccountsId == model.Account;
                    break;
            }
            switch (model.ProjectId)
            {
                case 0:
                    projectFilter = n => true;
                    break;
                default:
                    projectFilter = n => n.Request.ProjectId == model.ProjectId && n.Request.Type == "project" || n.SupplierContract.ProjectId == model.ProjectId ;
                    break;
            }
            switch (model.UnitId)
            {
                case 0:
                    unitFilter = n => true;
                    break;
                default:
                    unitFilter = n => n.Request.UnitId == model.UnitId;
                    break;
            }
            switch (model.State)
            {
                case "clear":
                    stateFilter = n => n.IsDone == true;
                    break;
                case "notClear":
                    stateFilter = n => n.IsDone == false;
                    break;
                default:
                    stateFilter = n => true;
                    break;
            }

            var list = entities.AsNoTracking().Include(n => n.SupplierContract).Include(n => n.SupplierContract.Supplier).Include(n =>n.SupplierContract.Project)
                .Include(n => n.Request).Include(n => n.Request.Supplier)
                .Include(n => n.Request.Project)
                .Include(n => n.Request.Unit)
                .Include(n => n.BankAccounts)
                .Where(supplierFilter)
                .Where(projectFilter)
                .Where(unitFilter)
                .Where(dateFilter)
                .Where(stateFilter)
                .Where(AccountFilter)
                .Where(n =>n.IsDeleted == false)
                .ToList();
            return list;
        }
        public IEnumerable<Models.Entities.Expenses> GetContractExpensesForProject(CreateProjectExpensesReportViewModel model)
        {
            var fromDate = model.FromDate.Date;
            var toDateExclusive = GetExclusiveUpperBound(model.ToDate);
            return entities.AsNoTracking()
                .Where(n => !n.IsDeleted
                            && n.SupplierContract != null
                            && n.SupplierContract.ProjectId == model.ProjectId)
                .Where(n => n.Date >= fromDate && n.Date < toDateExclusive)
                .Where(n => n.IsDone ==true);
        }

        public IEnumerable<Models.Entities.Expenses> GetRequestExpensesForProject(CreateProjectExpensesReportViewModel model)
        {
            var fromDate = model.FromDate.Date;
            var toDateExclusive = GetExclusiveUpperBound(model.ToDate);
            return entities.AsNoTracking().Include(n => n.Request)
                .Where(n => !n.IsDeleted
                            && n.Request != null
                            && n.Request.Type == "project")
                .Where(n => n.Request.ProjectId == model.ProjectId)
                .Where(n => n.Date >= fromDate && n.Date < toDateExclusive)
                .Where(n => n.IsDone == true);
        }

        public IEnumerable<Models.Entities.Expenses> GetExpensesForUnit(CreateProjectExpensesReportViewModel model)
        {
            var fromDate = model.FromDate.Date;
            var toDateExclusive = GetExclusiveUpperBound(model.ToDate);
            return entities.AsNoTracking().Include(n => n.Request)
                .Where(n => !n.IsDeleted
                            && n.Request != null
                            && n.Request.UnitId == model.UnitId)
                .Where(n => n.Date >= fromDate && n.Date < toDateExclusive)
                .Where(n => n.IsDone == true);
        }

        public IEnumerable<Models.Entities.Expenses> GetExpensesForSupplier(CreateSupplierExpensesReportViewModel model)
        {
            var fromDate = model.FromDate.Date;
            var toDateExclusive = GetExclusiveUpperBound(model.ToDate);
            return entities.AsNoTracking()
                .Include(n => n.SupplierContract)
                .Include(n => n.Request)
                .Include(n => n.Request.Project)
                .Include(n => n.Request.Unit)
                .Include(n => n.SupplierContract.Project)
                //.Include(n => n.Request.Supplier.TypeOfService)
                //.Include(n => n.SupplierContract.Supplier.TypeOfService)
                .Where(n => !n.IsDeleted
                            && (n.Request != null
                                && n.Request.SupplierId == model.SupplierId
                                || n.SupplierContract != null
                                && n.SupplierContract.SupplierId == model.SupplierId))
                .Where(n => n.Date >= fromDate && n.Date < toDateExclusive)
                .Where(n => n.IsDone == true);
        }

        public IEnumerable<Models.Entities.Expenses> GetExpensesToPay(DateTime Now, DateTime AddMonths)
        {
            return entities
                .Include(n => n.SupplierContract.Supplier)
                .Include(n => n.Request.Supplier)
                .Where(n => !n.IsDeleted)
                .Where(n => n.IsDone == false)
                .Where(n => n.Date <= AddMonths).OrderByDescending(n => n.Date);
        }


        public Models.Entities.Expenses GetExpensesToClear(int id)
        {
            return entities
                .Include(n => n.Request)
                .Include(n => n.SupplierContract)
                .Include(n => n.Request.Project)
                .Include(n => n.SupplierContract.Project)
                .FirstOrDefault(n => n.Id == id);
        }


        public IEnumerable<Models.Entities.Expenses> DebitsReport(CreateDebitsReportViewModel model)
        {
            var fromDate = model.FromDate.Date;
            var toDateExclusive = GetExclusiveUpperBound(model.ToDate);
            var list = entities
                        .Where(n => n.IsDeleted == false)
                        .Where(n => n.SupplierContract.ProjectId == model.ProjectId || n.Request.ProjectId == model.ProjectId)
                        .Where(n => n.BankAccountsId == model.AccountId)
                        .Where(n => n.Date >= fromDate && n.Date < toDateExclusive)
                        .Include(n => n.SupplierContract.Project)
                        .Include(n => n.Request.Project)
                        .Include(n => n.BankAccounts);

            return list;
        }

        public IEnumerable<Models.Entities.Expenses> GetRefundMoneyExpensesForUnit(CreateProjectExpensesReportViewModel model)
        {
            var fromDate = model.FromDate.Date;
            var toDateExclusive = GetExclusiveUpperBound(model.ToDate);
            return entities.AsNoTracking().Include(n => n.Request)
                           .Where(n => !n.IsDeleted
                                       && n.Request != null
                                       && n.Request.UnitId == model.UnitId)
                           .Where(n => n.Date >= fromDate && n.Date < toDateExclusive)
                           .Where(n => n.Request.SupplierId == 1008)
                           .Where(n => n.IsDone == true);
        }

        public IEnumerable<Models.Entities.Expenses> GetExpensesWithoutRefundMoneyForUnit(CreateProjectExpensesReportViewModel model)
        {
            var fromDate = model.FromDate.Date;
            var toDateExclusive = GetExclusiveUpperBound(model.ToDate);
            return entities.AsNoTracking().Include(n => n.Request)
                                       .Where(n => !n.IsDeleted
                                                   && n.Request != null
                                                   && n.Request.UnitId == model.UnitId)
                                       .Where(n => n.Date >= fromDate && n.Date < toDateExclusive)
                                       .Where(n => n.Request.SupplierId != 1008)
                                       .Where(n => n.IsDone == true);
        }

        public IReadOnlyList<ProjectExpenseAmountRow> GetProjectExpenseAmounts(
            CreateProjectExpensesReportViewModel model)
        {
            var fromDate = model.FromDate.Date;
            var toDateExclusive = GetExclusiveUpperBound(model.ToDate);
            return entities.AsNoTracking()
            .Where(expense => !expense.IsDeleted
                              && expense.IsDone
                              && expense.Date >= fromDate
                              && expense.Date < toDateExclusive
                              && (expense.SupplierContractId != null
                                  && expense.SupplierContract != null
                                  && expense.SupplierContract.ProjectId == model.ProjectId
                                  || expense.RequestId != null
                                  && expense.Request != null
                                  && expense.Request.ProjectId == model.ProjectId))
            .Select(expense => new ProjectExpenseAmountRow(
                expense.Amount,
                expense.Request == null ? null : expense.Request.UnitId,
                expense.Request == null ? null : expense.Request.SupplierId,
                expense.SupplierContractId != null,
                expense.Request != null && expense.Request.Type == "project"))
            .ToList();
        }

        public async Task<IReadOnlyList<ViewModels.Dashboard.DashboardUpcomingExpenseRow>> GetDashboardUpcomingAsync(
            DateTime asOfDate, CancellationToken cancellationToken = default)
        {
            var from = asOfDate.Date;
            var toExclusive = from.AddDays(31);
            var postings = _context.Set<BankAccountTransaction>();
            return await entities.AsNoTracking()
                .Where(expense => !expense.IsDeleted && !expense.IsDone
                    && expense.DueDate.HasValue && expense.DueDate >= from && expense.DueDate < toExclusive
                    && !postings.Any(posting => posting.ExpenseId == expense.Id
                        && (posting.TransactionType == BankAccountTransactionType.ExpensePayment
                            || posting.TransactionType == BankAccountTransactionType.ExpenseReversal)))
                .OrderBy(expense => expense.DueDate).ThenBy(expense => expense.Id)
                .Select(expense => new ViewModels.Dashboard.DashboardUpcomingExpenseRow(
                    expense.Id, expense.Description,
                    expense.SupplierContractId != null ? expense.SupplierContract.Supplier.Name : expense.Request.Supplier == null ? "Unassigned" : expense.Request.Supplier.Name,
                    expense.SupplierContractId != null ? "SC-" + expense.SupplierContractId : expense.Request.UniqueColm,
                    expense.SupplierContractId != null ? expense.SupplierContract.Project.Name : expense.Request.Project == null ? "Property unavailable" : expense.Request.Project.Name,
                    expense.Amount, expense.DueDate!.Value, expense.BankName, expense.ChequeNumber))
                .ToListAsync(cancellationToken);
        }

        public async Task<ViewModels.Dashboard.DashboardExpenseSummaryRow> GetDashboardSummaryAsync(
            DateTime currentMonthFrom,
            DateTime currentMonthTo,
            CancellationToken cancellationToken = default)
        {
            var postings = _context.Set<BankAccountTransaction>();
            return await entities.AsNoTracking()
                .Where(expense => !expense.IsDeleted)
                .GroupBy(_ => 1)
                .Select(group => new ViewModels.Dashboard.DashboardExpenseSummaryRow(
                    group.Sum(expense => expense.Amount),
                    group.Sum(expense => expense.Date >= currentMonthFrom
                                         && expense.Date < currentMonthTo
                        ? expense.Amount
                        : 0m),
                    group.Sum(expense => !expense.IsDone
                                         && !postings.Any(posting => posting.ExpenseId == expense.Id
                                             && (posting.TransactionType == BankAccountTransactionType.ExpensePayment
                                                 || posting.TransactionType == BankAccountTransactionType.ExpenseReversal))
                        ? expense.Amount
                        : 0m),
                    group.Count()))
                .SingleOrDefaultAsync(cancellationToken)
                ?? new ViewModels.Dashboard.DashboardExpenseSummaryRow(0m, 0m, 0m, 0);
        }

        public async Task<IReadOnlyList<ViewModels.Dashboard.DashboardExpenseAmountRow>> GetDashboardTrendAsync(
            DateTime fromInclusive,
            DateTime toExclusive,
            CancellationToken cancellationToken = default) => await entities.AsNoTracking()
            .Where(expense => !expense.IsDeleted
                              && expense.Date >= fromInclusive
                              && expense.Date < toExclusive)
            .Select(expense => new ViewModels.Dashboard.DashboardExpenseAmountRow(
                expense.Date,
                expense.Amount))
            .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<ViewModels.Dashboard.DashboardRecentExpenseRow>> GetDashboardRecentAsync(
            int count,
            CancellationToken cancellationToken = default)
        {
            var postings = _context.Set<BankAccountTransaction>();
            return await entities.AsNoTracking()
                .Where(expense => !expense.IsDeleted)
                .OrderByDescending(expense => expense.Date)
                .ThenByDescending(expense => expense.Id)
                .Take(count)
                .Select(expense => new ViewModels.Dashboard.DashboardRecentExpenseRow(
                    expense.Id,
                    expense.Description,
                    expense.SupplierContractId != null
                        ? expense.SupplierContract.Supplier.Name
                        : expense.Request.Supplier.Name,
                    expense.SupplierContractId != null
                        ? "SC-" + expense.SupplierContractId
                        : expense.Request.UniqueColm,
                    expense.SupplierContractId != null ? "Supplier Contract" : "Request",
                    expense.Amount,
                    expense.Date,
                    expense.IsDone,
                    postings.Any(posting => posting.ExpenseId == expense.Id
                        && posting.TransactionType == BankAccountTransactionType.ExpensePayment),
                    postings.Any(posting => posting.ExpenseId == expense.Id
                        && posting.TransactionType == BankAccountTransactionType.ExpenseReversal),
                    expense.BankAccounts == null ? null : expense.BankAccounts.AccountName))
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Models.Entities.Expenses>> GetClearedUnitExpensesForMainReportAsync(
            int projectId,
            DateTime fromDate,
            DateTime toDate,
            CancellationToken cancellationToken = default, IReadOnlyCollection<int>? unitIds = null)
        {
            var fromDateInclusive = fromDate.Date;
            var toDateExclusive = GetExclusiveUpperBound(toDate);
            var postings = _context.Set<BankAccountTransaction>();
            return await entities.AsNoTracking()
                .Include(expense => expense.Request)
                .Include(expense => expense.SupplierContract)
                .Where(expense => unitIds == null || unitIds.Contains(expense.RequestId != null ? expense.Request.UnitId!.Value : expense.SupplierContract.UnitId!.Value))
                .Where(expense => !expense.IsDeleted
                                  && postings.Any(posting => posting.ExpenseId == expense.Id
                                      && posting.TransactionType == BankAccountTransactionType.ExpensePayment)
                                  && !postings.Any(posting => posting.ExpenseId == expense.Id
                                      && posting.TransactionType == BankAccountTransactionType.ExpenseReversal)
                                  && expense.Date >= fromDateInclusive
                                  && expense.Date < toDateExclusive
                                  && (expense.RequestId != null
                                      && expense.Request != null
                                      && expense.Request.UnitId != null
                                      && expense.Request.ProjectId == projectId
                                      || expense.SupplierContractId != null
                                      && expense.SupplierContract != null
                                      && expense.SupplierContract.UnitId != null
                                      && expense.SupplierContract.ProjectId == projectId))
                .OrderBy(expense => expense.RequestId != null
                    ? expense.Request.UnitId
                    : expense.SupplierContract.UnitId)
                .ThenBy(expense => expense.Date)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ViewModels.Report.UnitFinancialExpenseQueryRow>>
            GetForUnitFinancialHistoryAsync(
                int unitId,
                CancellationToken cancellationToken = default)
        {
            var postings = _context.Set<BankAccountTransaction>();
            return await entities.AsNoTracking()
            .Where(expense => !expense.IsDeleted
                              && (expense.RequestId != null
                                  && expense.Request != null
                                  && expense.Request.UnitId == unitId
                                  || expense.SupplierContractId != null
                                  && expense.SupplierContract != null
                                  && expense.SupplierContract.UnitId == unitId))
            .OrderBy(expense => expense.Date)
            .ThenBy(expense => expense.Id)
            .Select(expense => new ViewModels.Report.UnitFinancialExpenseQueryRow(
                expense.Id,
                expense.Date,
                expense.RequestId != null
                    ? expense.Request.TypeOfService.Name
                    : expense.SupplierContract.Services.Any() ? string.Join(", ", expense.SupplierContract.Services.OrderBy(link => link.TypeOfService.Name).Select(link => link.TypeOfService.Name)) : expense.SupplierContract.TypeOfService == null
                        ? "Legacy service unspecified"
                        : expense.SupplierContract.TypeOfService.Name,
                expense.Description,
                expense.Amount,
                expense.RequestId,
                expense.RequestId != null
                    ? expense.Request.UniqueColm
                    : "SC-" + expense.SupplierContractId,
                expense.RequestId != null
                    ? expense.Request.SupplierId ?? 0
                    : expense.SupplierContract.SupplierId,
                expense.RequestId != null
                    ? expense.Request.Supplier == null ? "Unassigned" : expense.Request.Supplier.Name
                    : expense.SupplierContract.Supplier.Name,
                expense.SupplierContractId,
                expense.IsDone,
                postings.Any(posting => posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpensePayment),
                postings.Any(posting => posting.ExpenseId == expense.Id
                    && posting.TransactionType == BankAccountTransactionType.ExpenseReversal)))
            .ToListAsync(cancellationToken);
        }

        private static DateTime GetExclusiveUpperBound(DateTime value) =>
            value.Date == DateTime.MaxValue.Date ? DateTime.MaxValue : value.Date.AddDays(1);
    }
}
