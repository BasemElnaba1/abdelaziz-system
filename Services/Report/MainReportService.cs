using Microsoft.EntityFrameworkCore;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.ViewModels.Report;
using ContractEntity = HossamFullAuth.Models.Entities.Contract;

namespace HossamFullAuth.Services.Report;

public sealed class MainReportService : IMainReportService
{
    internal const string PaymentClassificationUnavailableMessage =
        "Some collected payments predate obligation-period tracking. Their amounts are shown as " +
        "Unclassified and are not guessed from the collection date.";

    private readonly IUnitOfWork _unitOfWork;
    private readonly HossamFullAuth.Data.AppDbContext? _context;
    private readonly HossamFullAuth.Services.Pagination.ListPagination? _pagination;
    private readonly FinancialReportPaymentAggregator _financialAggregator;

    public MainReportService(
        IUnitOfWork unitOfWork,
        IPaymentFinancialCollectionEvaluator financialCollectionEvaluator,
        HossamFullAuth.Data.AppDbContext? context = null, HossamFullAuth.Services.Pagination.ListPagination? pagination = null)
    {
        _unitOfWork = unitOfWork;
        _context = context;
        _pagination = pagination;
        _financialAggregator = new FinancialReportPaymentAggregator(financialCollectionEvaluator);
    }

    public async Task<MainReportViewModel> BuildPageAsync(MainReportFilterViewModel filters, bool includeReport, CancellationToken cancellationToken = default)
    {
        // Preserve existing q links while making filters explicit for both page and exports.
        filters.Search ??= _pagination?.Value("q");
        if (!includeReport || _context == null || _pagination == null)
            return await BuildSliceAsync(filters, includeReport, cancellationToken);
        var (projectId, _, _) = RequireValidFilter(filters);
        var units = _context.Units.AsNoTracking().Where(u => !u.IsDeleted && u.ProjectId == projectId);
        units = FilterUnits(units, filters);
        var page = await _pagination.ApplyAsync(units.OrderBy(u => u.Name).ThenBy(u => u.Id), cancellationToken);
        var ids = await page.Select(u => u.Id).ToListAsync(cancellationToken);
        var result = await BuildSliceAsync(filters, true, cancellationToken, ids);
        // Vacancy intervals and financial classifications require the complete filtered scope.
        // Aggregate bounded database slices without retaining every report row in memory.
        var summaries = new List<MainReportTotalsViewModel>();
        var count = _pagination.Model!.TotalRecords;
        for (var offset = 0; offset < count; offset += 100)
        {
            var sliceIds = await units.OrderBy(u => u.Name).ThenBy(u => u.Id).Skip(offset).Take(100).Select(u => u.Id).ToListAsync(cancellationToken);
            summaries.Add((await BuildSliceAsync(filters, true, cancellationToken, sliceIds)).Totals);
        }
        var totals = new MainReportTotalsViewModel
        {
            ContractValue = summaries.Sum(s => s.ContractValue),
            PreviousYearCollected = summaries.Sum(s => s.PreviousYearCollected),
            CurrentYearCollected = summaries.Sum(s => s.CurrentYearCollected),
            DeferredToNextYear = summaries.Sum(s => s.DeferredToNextYear),
            UnclassifiedCollected = summaries.Sum(s => s.UnclassifiedCollected),
            CollectedAmount = summaries.Sum(s => s.CollectedAmount),
            CollectedDateUnknownAmount = summaries.Sum(s => s.CollectedDateUnknownAmount),
            PendingAmount = summaries.Sum(s => s.PendingAmount),
            AwaitingChequeClearanceAmount = summaries.Sum(s => s.AwaitingChequeClearanceAmount),
            ReturnedAmount = summaries.Sum(s => s.ReturnedAmount),
            RequiresReviewAmount = summaries.Sum(s => s.RequiresReviewAmount),
            RequiresReviewCount = summaries.Sum(s => s.RequiresReviewCount),
            TotalApplicableObligations = summaries.Sum(s => s.TotalApplicableObligations),
            UnitExpenses = summaries.Sum(s => s.UnitExpenses),
            NetIncome = summaries.Sum(s => s.NetIncome),
            VacantDays = summaries.Sum(s => s.VacantDays),
            AverageVacantDays = count == 0 ? 0 : summaries.Sum(s => (decimal)s.VacantDays) / count
        };
        return new MainReportViewModel
        {
            Filters = result.Filters, Properties = result.Properties, PropertyName = result.PropertyName,
            Rows = result.Rows, Totals = totals, HasReport = true,
            PaymentClassificationAvailable = totals.UnclassifiedCollected == 0 && totals.CollectedDateUnknownAmount == 0 && totals.RequiresReviewAmount == 0,
            PaymentClassificationMessage = BuildMainReportWarning(totals.UnclassifiedCollected, totals.CollectedDateUnknownAmount, totals.RequiresReviewAmount, totals.RequiresReviewCount)
        };
    }

    private async Task<MainReportViewModel> BuildSliceAsync(
        MainReportFilterViewModel filters,
        bool includeReport,
        CancellationToken cancellationToken = default, IReadOnlyCollection<int>? unitIds = null)
    {
        ArgumentNullException.ThrowIfNull(filters);
        cancellationToken.ThrowIfCancellationRequested();

        var properties = await _unitOfWork.ProjectRepository
            .GetMainReportOptionsAsync(cancellationToken);

        if (!includeReport)
        {
            return EmptyPage(filters, properties);
        }

        var (projectId, fromDate, toDate) = RequireValidFilter(filters);
        var property = properties.FirstOrDefault(item => item.Id == projectId)
            ?? throw new KeyNotFoundException("The selected property no longer exists.");

        var units = await _unitOfWork.UnitRepository.GetForMainReportAsync(projectId, cancellationToken, unitIds);
        units = FilterUnits(units.AsQueryable(), filters).ToList();
        unitIds = units.Select(unit => unit.Id).ToArray();
        var primaryContracts = await _unitOfWork.ContractRepository
            .GetForMainReportAsync(projectId, fromDate, toDate, cancellationToken, unitIds);
        var linkedContracts = await _unitOfWork.MultiUnitRepository
            .GetForMainReportAsync(projectId, fromDate, toDate, cancellationToken, unitIds);

        var allContracts = primaryContracts
            .Concat(linkedContracts.Select(link => link.Contract))
            .GroupBy(contract => contract.Id)
            .Select(group => group.First())
            .ToList();
        var contractIds = allContracts.Select(contract => contract.Id).ToArray();

        IReadOnlyList<Termination> terminations = [];
        IReadOnlyList<CloseContract> closures = [];
        IReadOnlyList<CaseContract> cases = [];
        if (contractIds.Length > 0)
        {
            terminations = await _unitOfWork.TerminationRepository
                .GetForMainReportAsync(contractIds, cancellationToken);
            closures = await _unitOfWork.CloseContractRepository
                .GetForMainReportAsync(contractIds, cancellationToken);
            cases = await _unitOfWork.CaseContractRepository
                .GetForMainReportAsync(contractIds, cancellationToken);
        }

        var expenses = await _unitOfWork.ExpensesRepository
            .GetClearedUnitExpensesForMainReportAsync(projectId, fromDate, toDate, cancellationToken, unitIds);
        var payments = await _unitOfWork.PaymentRepository
            .GetMainReportCandidatesAsync(projectId, cancellationToken, unitIds);
        var financialFacts = await _financialAggregator.EvaluateManyAsync(
            payments.Select(payment => (payment.PaymentId, payment.Amount, payment.DueDate)),
            cancellationToken);

        var effectiveEnds = BuildEffectiveContractEnds(allContracts, terminations, closures, cases);
        var primaryByUnit = primaryContracts
            .GroupBy(contract => contract.UnitId)
            .ToDictionary(group => group.Key, group => group.ToList());
        var linkedByUnit = linkedContracts
            .GroupBy(link => link.UnitId)
            .ToDictionary(group => group.Key, group => group.Select(link => link.Contract).ToList());
        var expensesByUnit = expenses
            .Select(expense => new
            {
                UnitId = expense.Request?.UnitId ?? expense.SupplierContract?.UnitId,
                expense.Amount
            })
            .Where(expense => expense.UnitId.HasValue)
            .GroupBy(expense => expense.UnitId.GetValueOrDefault())
            .ToDictionary(group => group.Key, group => group.Sum(expense => expense.Amount));
        var paymentsByUnit = payments
            .GroupBy(payment => payment.UnitId)
            .ToDictionary(
                group => group.Key,
                group => ClassifyPayments(group, financialFacts, fromDate, toDate));

        var rows = new List<MainReportRowViewModel>(units.Count);
        foreach (var unit in units)
        {
            primaryByUnit.TryGetValue(unit.Id, out var primaryForUnit);
            linkedByUnit.TryGetValue(unit.Id, out var linkedForUnit);

            var occupancyContracts = (primaryForUnit ?? [])
                .Concat(linkedForUnit ?? [])
                .GroupBy(contract => contract.Id)
                .Select(group => group.First())
                .Select(contract => new
                {
                    Contract = contract,
                    EffectiveEnd = effectiveEnds[contract.Id]
                })
                .Where(item => item.Contract.StartDate.Date <= toDate
                               && item.EffectiveEnd >= fromDate)
                .OrderBy(item => item.Contract.StartDate)
                .ThenBy(item => item.EffectiveEnd)
                .ToList();

            var primaryFinancialContracts = (primaryForUnit ?? [])
                .Where(contract => contract.StartDate.Date <= toDate
                                   && effectiveEnds[contract.Id] >= fromDate)
                .GroupBy(contract => contract.Id)
                .Select(group => group.First())
                .ToList();
            var collected = paymentsByUnit.GetValueOrDefault(unit.Id) ?? new PaymentClassification();

            rows.Add(new MainReportRowViewModel
            {
                UnitId = unit.Id,
                UnitNumber = unit.Name,
                ContractStartDate = occupancyContracts.Count == 0
                    ? null
                    : occupancyContracts.Min(item => item.Contract.StartDate.Date),
                ContractEndDate = occupancyContracts.Count == 0
                    ? null
                    : occupancyContracts.Max(item => item.EffectiveEnd),
                ContractValue = primaryFinancialContracts.Sum(contract => contract.ContractAmount),
                PreviousYearCollected = collected.Previous,
                CurrentYearCollected = collected.Current,
                DeferredToNextYear = collected.Deferred,
                UnclassifiedCollected = collected.Unclassified,
                CollectedAmount = collected.TotalCollected,
                CollectedDateUnknownAmount = collected.CollectedDateUnknown,
                PendingAmount = collected.Outstanding,
                AwaitingChequeClearanceAmount = collected.AwaitingChequeClearance,
                ReturnedAmount = collected.Returned,
                RequiresReviewAmount = collected.RequiresReview,
                RequiresReviewCount = collected.RequiresReviewCount,
                TotalApplicableObligations = collected.TotalApplicable,
                UnitExpenses = expensesByUnit.GetValueOrDefault(unit.Id),
                NetIncome = collected.TotalCollected - expensesByUnit.GetValueOrDefault(unit.Id),
                VacantDays = MainReportCalculator.CalculateVacantDays(
                    fromDate,
                    toDate,
                    occupancyContracts.Select(item => new MainReportOccupancyInterval(
                        item.Contract.StartDate,
                        item.EffectiveEnd))),
                CurrentStatus = unit.State.ToString()
            });
        }

        var totalVacantDays = rows.Sum(row => row.VacantDays);
        var unclassifiedTotal = rows.Sum(row => row.UnclassifiedCollected);
        var unknownCollectionDateTotal = rows.Sum(row => row.CollectedDateUnknownAmount);
        var reviewTotal = rows.Sum(row => row.RequiresReviewAmount);
        var reviewCount = rows.Sum(row => row.RequiresReviewCount);
        return new MainReportViewModel
        {
            Filters = CopyFilter(filters, fromDate, toDate),
            Properties = properties,
            PropertyName = property.Name,
            Rows = rows,
            Totals = new MainReportTotalsViewModel
            {
                ContractValue = rows.Sum(row => row.ContractValue),
                PreviousYearCollected = rows.Sum(row => row.PreviousYearCollected ?? 0m),
                CurrentYearCollected = rows.Sum(row => row.CurrentYearCollected ?? 0m),
                DeferredToNextYear = rows.Sum(row => row.DeferredToNextYear ?? 0m),
                UnclassifiedCollected = unclassifiedTotal,
                CollectedAmount = rows.Sum(row => row.CollectedAmount),
                PendingAmount = rows.Sum(row => row.PendingAmount),
                CollectedDateUnknownAmount = unknownCollectionDateTotal,
                AwaitingChequeClearanceAmount = rows.Sum(row => row.AwaitingChequeClearanceAmount),
                ReturnedAmount = rows.Sum(row => row.ReturnedAmount),
                RequiresReviewAmount = reviewTotal,
                RequiresReviewCount = reviewCount,
                TotalApplicableObligations = rows.Sum(row => row.TotalApplicableObligations),
                UnitExpenses = rows.Sum(row => row.UnitExpenses),
                NetIncome = rows.Sum(row => row.NetIncome),
                VacantDays = totalVacantDays,
                AverageVacantDays = rows.Count == 0 ? 0 : (decimal)totalVacantDays / rows.Count
            },
            HasReport = true,
            PaymentClassificationAvailable = unclassifiedTotal == 0
                                             && unknownCollectionDateTotal == 0
                                             && reviewTotal == 0,
            PaymentClassificationMessage = BuildMainReportWarning(
                unclassifiedTotal,
                unknownCollectionDateTotal,
                reviewTotal,
                reviewCount)
        };
    }

    public async Task<MainReportExportFile> ExportExcelAsync(
        MainReportFilterViewModel filters,
        CancellationToken cancellationToken = default)
    {
        var report = await BuildSliceAsync(filters, true, cancellationToken);
        var fileName = BuildFileName("xlsx", report);
        return new MainReportExportFile(
            MainReportDocumentWriter.CreateExcel(report),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            fileName);
    }

    public async Task<MainReportExportFile> ExportPdfAsync(
        MainReportFilterViewModel filters,
        CancellationToken cancellationToken = default)
    {
        var report = await BuildSliceAsync(filters, true, cancellationToken);
        var fileName = BuildFileName("pdf", report);
        return new MainReportExportFile(
            MainReportDocumentWriter.CreatePdf(report),
            "application/pdf",
            fileName);
    }

    public async Task<UnitFinancialHistoryViewModel> BuildUnitFinancialHistoryAsync(
        UnitFinancialHistoryFilterViewModel filters,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filters);
        cancellationToken.ThrowIfCancellationRequested();
        var (requestedFrom, requestedTo) = RequireValidUnitFilter(filters);

        var header = await _unitOfWork.UnitRepository
            .GetFinancialHistoryHeaderAsync(filters.UnitId, cancellationToken)
            ?? throw new KeyNotFoundException("The selected unit no longer exists.");
        var primaryContracts = await _unitOfWork.ContractRepository
            .GetForUnitFinancialHistoryAsync(filters.UnitId, cancellationToken);
        var linkedContracts = await _unitOfWork.MultiUnitRepository
            .GetForUnitFinancialHistoryAsync(filters.UnitId, cancellationToken);
        var contracts = primaryContracts.Concat(linkedContracts)
            .GroupBy(contract => contract.ContractId)
            .Select(group => group.OrderByDescending(contract => contract.IsPrimaryUnit).First())
            .OrderBy(contract => contract.StartDate)
            .ThenBy(contract => contract.ContractId)
            .ToList();
        var contractIds = contracts.Select(contract => contract.ContractId).ToArray();

        IReadOnlyList<Termination> terminations = [];
        IReadOnlyList<CloseContract> closures = [];
        IReadOnlyList<CaseContract> cases = [];
        IReadOnlyList<UnitFinancialPaymentQueryRow> payments = [];
        if (contractIds.Length > 0)
        {
            terminations = await _unitOfWork.TerminationRepository
                .GetForMainReportAsync(contractIds, cancellationToken);
            closures = await _unitOfWork.CloseContractRepository
                .GetForMainReportAsync(contractIds, cancellationToken);
            cases = await _unitOfWork.CaseContractRepository
                .GetForMainReportAsync(contractIds, cancellationToken);
            payments = await _unitOfWork.PaymentRepository
                .GetForUnitFinancialHistoryAsync(contractIds, cancellationToken);
        }
        var financialFacts = await _financialAggregator.EvaluateManyAsync(
            payments.Select(payment => (payment.PaymentId, payment.Amount, payment.PaymentDate)),
            cancellationToken);

        var expenses = await _unitOfWork.ExpensesRepository
            .GetForUnitFinancialHistoryAsync(filters.UnitId, cancellationToken);
        var statusHistory = await _unitOfWork.UnitHistoryRepository
            .GetForFinancialHistoryAsync(filters.UnitId, cancellationToken);

        var today = DateTime.Today;
        var allTime = !requestedFrom.HasValue;
        var periodStart = requestedFrom ?? EarliestRecordedDate(
            header.RecordedDate,
            contracts,
            payments,
            expenses,
            statusHistory,
            today);
        var periodEnd = requestedTo ?? today;
        var effectiveEnds = BuildEffectiveContractEnds(contracts, terminations, closures, cases);
        var contractsInPeriod = contracts
            .Where(contract => contract.StartDate.Date <= periodEnd
                               && effectiveEnds[contract.ContractId] >= periodStart)
            .ToList();
        var paymentsInPeriod = payments
            .Where(payment => IsPaymentInPeriod(
                financialFacts[payment.PaymentId], periodStart, periodEnd, allTime))
            .ToList();
        var expensesInPeriod = expenses
            .Where(expense => expense.Date.Date >= periodStart && expense.Date.Date <= periodEnd)
            .ToList();
        var primaryIds = primaryContracts.Select(contract => contract.ContractId).ToHashSet();
        var primaryPayments = paymentsInPeriod
            .Where(payment => primaryIds.Contains(payment.ContractId))
            .ToList();
        var primaryFinancialFacts = primaryPayments
            .Select(payment => financialFacts[payment.PaymentId])
            .ToList();
        var clearedIncome = AmountFor(primaryFinancialFacts, FinancialCollectionStatus.Collected);
        var pendingAmount = AmountFor(primaryFinancialFacts, FinancialCollectionStatus.Outstanding);
        var awaitingAmount = AmountFor(
            primaryFinancialFacts, FinancialCollectionStatus.AwaitingChequeClearance);
        var returnedAmount = AmountFor(primaryFinancialFacts, FinancialCollectionStatus.Returned);
        var reviewAmount = AmountFor(primaryFinancialFacts, FinancialCollectionStatus.ReviewRequired);
        var collectedDateUnknown = payments
            .Where(payment => primaryIds.Contains(payment.ContractId)
                              && (allTime
                                  || payment.PaymentDate.Date >= periodStart
                                  && payment.PaymentDate.Date <= periodEnd))
            .Select(payment => financialFacts[payment.PaymentId])
            .Where(payment => payment.Status == FinancialCollectionStatus.Collected
                              && !payment.CollectionDate.HasValue)
            .Sum(payment => payment.Amount);
        var classifiedExpenses = expensesInPeriod
            .Select(expense => (
                Expense: expense,
                Status: ExpenseReportingPresentation.Resolve(
                    expense.IsDone,
                    expense.HasPaymentPosting,
                    expense.HasReversalPosting)))
            .ToList();
        var clearedExpenses = classifiedExpenses
            .Where(item => item.Status == ExpenseReportingStatus.Paid)
            .Sum(item => item.Expense.Amount);
        var pendingExpenses = classifiedExpenses
            .Where(item => item.Status == ExpenseReportingStatus.Pending)
            .Sum(item => item.Expense.Amount);

        var occupancyIntervals = contractsInPeriod.Select(contract => new MainReportOccupancyInterval(
            contract.StartDate,
            effectiveEnds[contract.ContractId]));
        var vacantDays = MainReportCalculator.CalculateVacantDays(periodStart, periodEnd, occupancyIntervals);
        var totalDays = (periodEnd - periodStart).Days + 1;
        var occupiedDays = Math.Max(0, totalDays - vacantDays);
        var currentContract = contracts
            .Where(contract => contract.StartDate.Date <= today
                               && effectiveEnds[contract.ContractId] >= today)
            .OrderByDescending(contract => contract.IsPrimaryUnit)
            .ThenByDescending(contract => contract.StartDate)
            .FirstOrDefault();

        var contractRows = contractsInPeriod.Select(contract =>
        {
            var contractPayments = paymentsInPeriod
                .Where(payment => payment.ContractId == contract.ContractId)
                .ToList();
            var contractFacts = contractPayments
                .Select(payment => financialFacts[payment.PaymentId])
                .ToList();
            var contractCollectedDateUnknown = payments
                .Where(payment => payment.ContractId == contract.ContractId
                                  && (allTime
                                      || payment.PaymentDate.Date >= periodStart
                                      && payment.PaymentDate.Date <= periodEnd))
                .Select(payment => financialFacts[payment.PaymentId])
                .Where(payment => payment.Status == FinancialCollectionStatus.Collected
                                  && !payment.CollectionDate.HasValue)
                .Sum(payment => payment.Amount);
            return new UnitContractHistoryViewModel
            {
                ContractId = contract.ContractId,
                Tenant = contract.TenantName,
                StartDate = contract.StartDate.Date,
                EndDate = contract.EndDate.Date,
                EffectiveEndDate = effectiveEnds[contract.ContractId],
                ContractValue = contract.ContractValue,
                Status = DescribeContractStatus(contract, terminations, closures, cases),
                CollectedAmount = AmountFor(contractFacts, FinancialCollectionStatus.Collected),
                OutstandingAmount = AmountFor(contractFacts, FinancialCollectionStatus.Outstanding),
                AwaitingChequeClearanceAmount = AmountFor(
                    contractFacts, FinancialCollectionStatus.AwaitingChequeClearance),
                ReturnedAmount = AmountFor(contractFacts, FinancialCollectionStatus.Returned),
                RequiresReviewAmount = AmountFor(contractFacts, FinancialCollectionStatus.ReviewRequired),
                CollectedDateUnknownAmount = contractCollectedDateUnknown,
                IsPrimaryUnit = contract.IsPrimaryUnit
            };
        }).ToList();

        var paymentRows = paymentsInPeriod.Select(payment => new UnitPaymentHistoryViewModel
        {
            PaymentId = payment.PaymentId,
            ContractId = payment.ContractId,
            PaymentDate = payment.PaymentDate.Date,
            CollectionDate = financialFacts[payment.PaymentId].CollectionDate,
            FinancialStatus = financialFacts[payment.PaymentId].Status,
            State = DescribePaymentState(financialFacts[payment.PaymentId], periodEnd),
            Amount = payment.Amount,
            PaymentType = payment.PaymentMethod.ToString(),
            Tenant = payment.TenantName,
            ContractStartDate = payment.ContractStartDate.Date,
            ContractEndDate = payment.ContractEndDate.Date,
            ContractValue = payment.ContractValue,
            PeriodClassification = ClassifyPaymentPeriod(
                payment.ObligationPeriodStart,
                payment.ObligationPeriodEnd,
                periodStart,
                periodEnd),
            IsPrimaryUnit = primaryIds.Contains(payment.ContractId)
        }).ToList();

        var expenseRows = classifiedExpenses.Select(item => new UnitExpenseHistoryViewModel
        {
            ExpenseId = item.Expense.ExpenseId,
            Date = item.Expense.Date.Date,
            ExpenseType = item.Expense.ExpenseType,
            Description = item.Expense.Description,
            Amount = item.Expense.Amount,
            RequestId = item.Expense.RequestId,
            RequestReference = item.Expense.RequestReference,
            SupplierId = item.Expense.SupplierId,
            Supplier = item.Expense.SupplierName,
            SupplierContractId = item.Expense.SupplierContractId,
            Status = ExpenseReportingPresentation.Label(item.Status)
        }).ToList();

        var hasLinkedFinancials = contracts.Any(contract => !contract.IsPrimaryUnit);
        var missingCollectionDates = !allTime && payments.Any(payment =>
            primaryIds.Contains(payment.ContractId)
            && financialFacts[payment.PaymentId].Status == FinancialCollectionStatus.Collected
            && !financialFacts[payment.PaymentId].CollectionDate.HasValue);
        var reviewRequired = payments
            .Where(payment => primaryIds.Contains(payment.ContractId))
            .Select(payment => financialFacts[payment.PaymentId])
            .Where(payment => payment.Status == FinancialCollectionStatus.ReviewRequired)
            .ToList();
        return new UnitFinancialHistoryViewModel
        {
            Filters = new UnitFinancialHistoryFilterViewModel
            {
                UnitId = filters.UnitId,
                FromDate = requestedFrom,
                ToDate = requestedTo
            },
            Header = new UnitFinancialHeaderViewModel
            {
                UnitId = header.UnitId,
                PropertyId = header.PropertyId,
                PropertyName = header.PropertyName,
                UnitNumber = header.UnitNumber,
                UnitType = header.UnitType.ToString(),
                CurrentStatus = header.CurrentStatus.ToString(),
                CurrentTenant = currentContract?.TenantName,
                CurrentContractId = currentContract?.ContractId,
                CurrentContractStart = currentContract?.StartDate.Date,
                CurrentContractEnd = currentContract is null
                    ? null
                    : effectiveEnds[currentContract.ContractId]
            },
            Summary = new UnitFinancialSummaryViewModel
            {
                ContractValue = contractsInPeriod
                    .Where(contract => contract.IsPrimaryUnit)
                    .Sum(contract => contract.ContractValue),
                CollectedIncome = clearedIncome,
                PendingAmount = pendingAmount,
                AwaitingChequeClearanceAmount = awaitingAmount,
                ReturnedAmount = returnedAmount,
                RequiresReviewAmount = reviewAmount,
                CollectedDateUnknownAmount = collectedDateUnknown,
                Expenses = clearedExpenses,
                PendingExpenses = pendingExpenses,
                NetIncome = clearedIncome - clearedExpenses,
                OccupiedDays = occupiedDays,
                VacantDays = vacantDays,
                OccupancyPercentage = totalDays == 0 ? 0 : occupiedDays * 100m / totalDays,
                ContractCount = contractsInPeriod.Count
            },
            Timeline = BuildTimeline(
                contracts,
                statusHistory,
                terminations,
                closures,
                cases,
                periodStart,
                periodEnd,
                today),
            Contracts = contractRows,
            Payments = paymentRows,
            Expenses = expenseRows,
            PaymentTotals = new UnitPaymentTotalsViewModel
            {
                TotalScheduled = clearedIncome + pendingAmount + awaitingAmount
                                 + returnedAmount + reviewAmount
                                 + (allTime ? 0m : collectedDateUnknown),
                TotalCollected = clearedIncome,
                TotalPending = pendingAmount,
                TotalAwaitingChequeClearance = awaitingAmount,
                TotalReturned = returnedAmount,
                TotalRequiresReview = reviewAmount,
                TotalCollectedDateUnknown = collectedDateUnknown
            },
            TotalUnitExpenses = clearedExpenses,
            IsAllTime = allTime,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            HasLinkedContractFinancials = hasLinkedFinancials,
            FinancialAttributionMessage = BuildFinancialAttributionMessage(
                hasLinkedFinancials,
                missingCollectionDates,
                reviewRequired.Sum(payment => payment.Amount),
                reviewRequired.Count)
        };
    }

    private static MainReportViewModel EmptyPage(
        MainReportFilterViewModel filters,
        IReadOnlyList<MainReportProjectOptionViewModel> properties) => new()
    {
        Filters = filters,
        Properties = properties,
        PaymentClassificationAvailable = true,
        PaymentClassificationMessage = string.Empty
    };

    private static (int ProjectId, DateTime FromDate, DateTime ToDate) RequireValidFilter(
        MainReportFilterViewModel filters)
    {
        if (!filters.ProjectId.HasValue || filters.ProjectId.Value <= 0)
        {
            throw new ArgumentException("Select a property.", nameof(filters));
        }

        if (!filters.FromDate.HasValue || !filters.ToDate.HasValue)
        {
            throw new ArgumentException("Enter both report dates.", nameof(filters));
        }

        var fromDate = filters.FromDate.Value.Date;
        var toDate = filters.ToDate.Value.Date;
        if (fromDate > toDate)
        {
            throw new ArgumentException("From Date must be on or before To Date.", nameof(filters));
        }

        return (filters.ProjectId.Value, fromDate, toDate);
    }

    private static (DateTime? FromDate, DateTime? ToDate) RequireValidUnitFilter(
        UnitFinancialHistoryFilterViewModel filters)
    {
        if (filters.UnitId <= 0)
        {
            throw new ArgumentException("A valid unit is required.", nameof(filters));
        }

        if (filters.FromDate.HasValue != filters.ToDate.HasValue)
        {
            throw new ArgumentException(
                "Enter both dates, or leave both empty for All Time.",
                nameof(filters));
        }

        if (!filters.FromDate.HasValue)
        {
            return (null, null);
        }

        var fromDate = filters.FromDate.Value.Date;
        var toDate = filters.ToDate!.Value.Date;
        if (fromDate > toDate)
        {
            throw new ArgumentException("From Date must be on or before To Date.", nameof(filters));
        }

        return (fromDate, toDate);
    }

    private static DateTime EarliestRecordedDate(
        DateTime unitRecordedDate,
        IReadOnlyCollection<UnitFinancialContractQueryRow> contracts,
        IReadOnlyCollection<UnitFinancialPaymentQueryRow> payments,
        IReadOnlyCollection<UnitFinancialExpenseQueryRow> expenses,
        IReadOnlyCollection<UnitStatusHistoryQueryRow> histories,
        DateTime today)
    {
        var dates = new List<DateTime> { unitRecordedDate.Date, today };
        dates.AddRange(contracts.Select(contract => contract.StartDate.Date));
        dates.AddRange(payments.Select(payment => payment.PaymentDate.Date));
        dates.AddRange(expenses.Select(expense => expense.Date.Date));
        dates.AddRange(histories.Select(history => history.Date.Date));
        return dates.Min();
    }

    private static bool IsPaymentInPeriod(
        FinancialReportPaymentResult payment,
        DateTime fromDate,
        DateTime toDate,
        bool allTime)
    {
        if (allTime)
        {
            return true;
        }

        var relevantDate = payment.Status == FinancialCollectionStatus.Collected
            ? payment.CollectionDate
            : payment.DueDate;
        return relevantDate.HasValue
               && relevantDate.Value.Date >= fromDate
               && relevantDate.Value.Date <= toDate;
    }

    private static string ClassifyPaymentPeriod(
        DateTime? obligationStart,
        DateTime? obligationEnd,
        DateTime fromDate,
        DateTime toDate)
    {
        if (!obligationStart.HasValue || !obligationEnd.HasValue)
        {
            return "Unclassified";
        }

        if (obligationEnd.Value.Date < fromDate)
        {
            return "Previous";
        }

        if (obligationStart.Value.Date > toDate)
        {
            return "Deferred";
        }

        return "Current";
    }

    private static string DescribePaymentState(
        FinancialReportPaymentResult payment,
        DateTime periodEnd)
    {
        if (payment.Status == FinancialCollectionStatus.Outstanding
            && payment.DueDate.Date > periodEnd)
        {
            return "Future";
        }

        return payment.Status switch
        {
            FinancialCollectionStatus.Collected when payment.CollectionDate.HasValue => "Collected",
            FinancialCollectionStatus.Collected => "Collected - Date Unknown",
            FinancialCollectionStatus.Outstanding => "Outstanding",
            FinancialCollectionStatus.AwaitingChequeClearance => "Awaiting Cheque Clearance",
            FinancialCollectionStatus.Returned => "Returned",
            FinancialCollectionStatus.ReviewRequired => "Requires Review",
            _ => "Requires Review"
        };
    }

    private static string DescribeContractStatus(
        UnitFinancialContractQueryRow contract,
        IReadOnlyCollection<Termination> terminations,
        IReadOnlyCollection<CloseContract> closures,
        IReadOnlyCollection<CaseContract> cases)
    {
        if (terminations.Any(item => item.ContractId == contract.ContractId))
        {
            return "Terminated";
        }

        if (closures.Any(item => item.ContractId == contract.ContractId))
        {
            return "Closed";
        }

        if (cases.Any(item => item.ContractId == contract.ContractId))
        {
            return "Case";
        }

        return contract.Status switch
        {
            ContractState.ReNew => "Renewed",
            ContractState.Terminate => "Terminated",
            ContractState.Close => "Closed",
            _ => contract.Status.ToString()
        };
    }

    private static IReadOnlyList<UnitStatusTimelineItemViewModel> BuildTimeline(
        IReadOnlyCollection<UnitFinancialContractQueryRow> contracts,
        IReadOnlyCollection<UnitStatusHistoryQueryRow> statusHistory,
        IReadOnlyCollection<Termination> terminations,
        IReadOnlyCollection<CloseContract> closures,
        IReadOnlyCollection<CaseContract> cases,
        DateTime periodStart,
        DateTime periodEnd,
        DateTime today)
    {
        var events = statusHistory.Select(history => new UnitStatusTimelineItemViewModel(
                history.Date.Date,
                "Unit status recorded",
                $"Unit status changed to {history.State}.",
                history.State.ToString()))
            .ToList();

        foreach (var contract in contracts)
        {
            if (contract.StartDate.Date <= today)
            {
                events.Add(new UnitStatusTimelineItemViewModel(
                    contract.StartDate.Date,
                    "Contract started",
                    $"Contract #{contract.ContractId} started for {contract.TenantName}." +
                    (contract.IsPrimaryUnit ? string.Empty : " Linked multi-unit occupancy."),
                    "Occupied"));
            }

            var lifecycle = terminations
                .Where(item => item.ContractId == contract.ContractId)
                .Select(item => (item.Date.Date, Event: "Contract terminated", Status: "Vacant"))
                .Concat(closures.Where(item => item.ContractId == contract.ContractId)
                    .Select(item => (item.Date.Date, Event: "Contract closed", Status: "Vacant")))
                .Concat(cases.Where(item => item.ContractId == contract.ContractId)
                    .Select(item => (item.Date.Date, Event: "Contract moved to case", Status: "Case")))
                .OrderBy(item => item.Date)
                .FirstOrDefault();

            if (lifecycle != default && lifecycle.Date <= today)
            {
                events.Add(new UnitStatusTimelineItemViewModel(
                    lifecycle.Date,
                    lifecycle.Event,
                    $"Contract #{contract.ContractId} for {contract.TenantName}.",
                    lifecycle.Status));
            }
            else if (contract.EndDate.Date <= today)
            {
                events.Add(new UnitStatusTimelineItemViewModel(
                    contract.EndDate.Date,
                    "Contract ended",
                    $"Contract #{contract.ContractId} for {contract.TenantName} reached its recorded end date.",
                    "Vacant"));
            }
        }

        return events
            .Where(item => item.Date >= periodStart && item.Date <= periodEnd)
            .GroupBy(item => new { item.Date, item.Event, item.Details, item.Status })
            .Select(group => group.First())
            .OrderBy(item => item.Date)
            .ThenBy(item => item.Event)
            .ToList();
    }

    private static string BuildFinancialAttributionMessage(
        bool hasLinkedContractFinancials,
        bool hasMissingCollectionDates,
        decimal reviewAmount,
        int reviewCount)
    {
        var messages = new List<string>();
        if (hasLinkedContractFinancials)
        {
            messages.Add(
                "Linked multi-unit contracts are shown for occupancy and history, but their financial values are excluded from this unit's totals because the data model has no per-unit allocation.");
        }

        if (hasMissingCollectionDates)
        {
            messages.Add(
                "Some legacy cleared payments have no reliable collection date and are excluded from the selected date-range totals; they remain visible in All Time.");
        }

        if (reviewCount > 0)
        {
            messages.Add(
                $"Financial data requiring review: AED {reviewAmount:N2} across {reviewCount} payment{(reviewCount == 1 ? string.Empty : "s")}.");
        }

        return string.Join(' ', messages);
    }

    private static IQueryable<HossamFullAuth.Models.Entities.Unit> FilterUnits(IQueryable<HossamFullAuth.Models.Entities.Unit> units, MainReportFilterViewModel filters)
    {
        var search = filters.Search?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(search))
            units = units.Where(unit => (unit.Name + " " + unit.FloorNo + " " + unit.PremiseNo).ToLower().Contains(search));
        if (filters.UnitType.HasValue) units = units.Where(unit => unit.TypeOfUnit == filters.UnitType.Value);
        if (filters.UnitStatus.HasValue) units = units.Where(unit => unit.State == filters.UnitStatus.Value);
        return units;
    }

    private static MainReportFilterViewModel CopyFilter(
        MainReportFilterViewModel source,
        DateTime fromDate,
        DateTime toDate) => new()
    {
        Search = source.Search,
        UnitType = source.UnitType,
        UnitStatus = source.UnitStatus,
        ProjectId = source.ProjectId,
        FromDate = fromDate,
        ToDate = toDate
    };

    private static Dictionary<int, DateTime> BuildEffectiveContractEnds(
        IReadOnlyCollection<ContractEntity> contracts,
        IReadOnlyCollection<Termination> terminations,
        IReadOnlyCollection<CloseContract> closures,
        IReadOnlyCollection<CaseContract> cases)
    {
        var lifecycleDates = terminations.Select(item => (item.ContractId, item.Date.Date))
            .Concat(closures.Select(item => (item.ContractId, item.Date.Date)))
            .Concat(cases.Select(item => (item.ContractId, item.Date.Date)))
            .GroupBy(item => item.ContractId)
            .ToDictionary(group => group.Key, group => group.Min(item => item.Item2));

        return contracts.ToDictionary(
            contract => contract.Id,
            contract => lifecycleDates.TryGetValue(contract.Id, out var lifecycleEnd)
                            && lifecycleEnd < contract.EndDate.Date
                ? lifecycleEnd
                : contract.EndDate.Date);
    }

    private static Dictionary<int, DateTime> BuildEffectiveContractEnds(
        IReadOnlyCollection<UnitFinancialContractQueryRow> contracts,
        IReadOnlyCollection<Termination> terminations,
        IReadOnlyCollection<CloseContract> closures,
        IReadOnlyCollection<CaseContract> cases)
    {
        var lifecycleDates = terminations.Select(item => (item.ContractId, item.Date.Date))
            .Concat(closures.Select(item => (item.ContractId, item.Date.Date)))
            .Concat(cases.Select(item => (item.ContractId, item.Date.Date)))
            .GroupBy(item => item.ContractId)
            .ToDictionary(group => group.Key, group => group.Min(item => item.Item2));

        return contracts.ToDictionary(
            contract => contract.ContractId,
            contract => lifecycleDates.TryGetValue(contract.ContractId, out var lifecycleEnd)
                        && lifecycleEnd < contract.EndDate.Date
                ? lifecycleEnd
                : contract.EndDate.Date);
    }

    private static string BuildFileName(string extension, MainReportViewModel report)
    {
        var propertyName = string.Concat(report.PropertyName
                .Where(character => !Path.GetInvalidFileNameChars().Contains(character)))
            .Trim()
            .Replace(' ', '-');
        if (string.IsNullOrWhiteSpace(propertyName))
        {
            propertyName = "Property";
        }

        return $"Main-Report-{propertyName}-{report.Filters.FromDate:yyyyMMdd}-{report.Filters.ToDate:yyyyMMdd}.{extension}";
    }

    private static PaymentClassification ClassifyPayments(
        IEnumerable<MainReportPaymentQueryRow> payments,
        IReadOnlyDictionary<int, FinancialReportPaymentResult> financialFacts,
        DateTime fromDate,
        DateTime toDate)
    {
        var result = new PaymentClassification();
        foreach (var payment in payments)
        {
            var financial = financialFacts[payment.PaymentId];
            if (financial.Status != FinancialCollectionStatus.Collected)
            {
                if (payment.DueDate.Date < fromDate || payment.DueDate.Date > toDate)
                {
                    continue;
                }

                switch (financial.Status)
                {
                    case FinancialCollectionStatus.Outstanding:
                        result.Outstanding += payment.Amount;
                        break;
                    case FinancialCollectionStatus.AwaitingChequeClearance:
                        result.AwaitingChequeClearance += payment.Amount;
                        break;
                    case FinancialCollectionStatus.Returned:
                        result.Returned += payment.Amount;
                        break;
                    case FinancialCollectionStatus.ReviewRequired:
                        result.RequiresReview += payment.Amount;
                        result.RequiresReviewCount++;
                        break;
                }
                continue;
            }

            if (!financial.CollectionDate.HasValue)
            {
                if (payment.DueDate.Date >= fromDate && payment.DueDate.Date <= toDate)
                {
                    result.CollectedDateUnknown += payment.Amount;
                }
                continue;
            }

            if (financial.CollectionDate.Value.Date < fromDate
                || financial.CollectionDate.Value.Date > toDate)
            {
                continue;
            }

            if (!payment.ObligationPeriodStart.HasValue || !payment.ObligationPeriodEnd.HasValue)
            {
                result.Unclassified += payment.Amount;
            }
            else if (payment.ObligationPeriodEnd.Value.Date < fromDate)
            {
                result.Previous += payment.Amount;
            }
            else if (payment.ObligationPeriodStart.Value.Date > toDate)
            {
                result.Deferred += payment.Amount;
            }
            else
            {
                result.Current += payment.Amount;
            }
        }

        return result;
    }

    private sealed class PaymentClassification
    {
        public decimal Previous { get; set; }
        public decimal Current { get; set; }
        public decimal Deferred { get; set; }
        public decimal Unclassified { get; set; }
        public decimal CollectedDateUnknown { get; set; }
        public decimal Outstanding { get; set; }
        public decimal AwaitingChequeClearance { get; set; }
        public decimal Returned { get; set; }
        public decimal RequiresReview { get; set; }
        public int RequiresReviewCount { get; set; }
        public decimal TotalCollected => Previous + Current + Deferred + Unclassified;
        public decimal TotalApplicable => TotalCollected + CollectedDateUnknown + Outstanding
                                          + AwaitingChequeClearance + Returned + RequiresReview;
    }

    private static decimal AmountFor(
        IEnumerable<FinancialReportPaymentResult> payments,
        FinancialCollectionStatus status) => payments
        .Where(payment => payment.Status == status)
        .Sum(payment => payment.Amount);

    private static string BuildMainReportWarning(
        decimal unclassifiedAmount,
        decimal unknownCollectionDateAmount,
        decimal reviewAmount,
        int reviewCount)
    {
        var messages = new List<string>();
        if (unclassifiedAmount > 0)
        {
            messages.Add(
                $"{PaymentClassificationUnavailableMessage} Unclassified collected amount: {unclassifiedAmount:N2}.");
        }

        if (unknownCollectionDateAmount > 0)
        {
            messages.Add(
                $"Collected payments with no reliable collection date are excluded from period income: AED {unknownCollectionDateAmount:N2}.");
        }

        if (reviewCount > 0)
        {
            messages.Add(
                $"Financial data requiring review: AED {reviewAmount:N2} across {reviewCount} payment{(reviewCount == 1 ? string.Empty : "s")}.");
        }

        return string.Join(' ', messages);
    }
}
