using HossamFullAuth.Models.Enums;
using HossamFullAuth.Repositories.Interfaces;
using HossamFullAuth.ViewModels.Dashboard;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.Services.Payment;

namespace HossamFullAuth.Services.Dashboard;

public sealed class DashboardManagerService : IDashboardManagerService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPaymentFinancialCollectionEvaluator _financialCollectionEvaluator;

    public DashboardManagerService(
        IUnitOfWork unitOfWork,
        IPaymentFinancialCollectionEvaluator financialCollectionEvaluator)
    {
        _unitOfWork = unitOfWork;
        _financialCollectionEvaluator = financialCollectionEvaluator;
    }

    public async Task<DashboardPageViewModel> GetDashboardAsync(
        string displayName,
        DateTime asOfDate,
        DashboardTrendPeriod trendPeriod = DashboardTrendPeriod.Year,
        CancellationToken cancellationToken = default)
    {
        var today = asOfDate.Date;
        var firstCurrentMonth = new DateTime(today.Year, today.Month, 1);
        var overviewFrom = firstCurrentMonth.AddMonths(-6);
        var overviewTo = firstCurrentMonth.AddMonths(1);

        var (trendFrom, trendTo, buckets) = BuildTrendBuckets(today, trendPeriod);

        var projectCount = await _unitOfWork.ProjectRepository.CountActiveAsync(cancellationToken);
        var occupancy = await _unitOfWork.UnitRepository.GetOccupancyCountsAsync(cancellationToken);
        var activeContracts = await _unitOfWork.ContractRepository.CountActiveAsync(today, cancellationToken);
        var overviewCandidates = await _unitOfWork.PaymentRepository.GetDashboardRevenueCandidatesAsync(
            overviewFrom,
            overviewTo,
            cancellationToken);
        var trendCandidates = await _unitOfWork.PaymentRepository.GetDashboardRevenueCandidatesAsync(
            trendFrom,
            trendTo,
            cancellationToken);
        var expiryRows = await _unitOfWork.ContractRepository.GetDashboardExpiryAsync(today, cancellationToken);
        var paymentEvaluations = await _financialCollectionEvaluator.EvaluateManyAsync(
            overviewCandidates.Select(payment => payment.PaymentId)
                .Concat(trendCandidates.Select(payment => payment.PaymentId))
                .Distinct()
                .ToArray(),
            cancellationToken);
        var overviewPayments = overviewCandidates
            .Where(payment => paymentEvaluations.TryGetValue(payment.PaymentId, out var evaluation)
                              && evaluation.Status == FinancialCollectionStatus.Collected
                              && evaluation.CollectionDate.HasValue
                              && evaluation.CollectionDate.Value >= overviewFrom
                              && evaluation.CollectionDate.Value < overviewTo)
            .Select(payment => new
            {
                Date = paymentEvaluations[payment.PaymentId].CollectionDate!.Value,
                payment.Amount
            })
            .ToList();
        var trendPayments = trendCandidates
            .Where(payment => paymentEvaluations.TryGetValue(payment.PaymentId, out var evaluation)
                              && evaluation.Status == FinancialCollectionStatus.Collected
                              && evaluation.CollectionDate.HasValue
                              && evaluation.CollectionDate.Value >= trendFrom
                              && evaluation.CollectionDate.Value < trendTo)
            .Select(payment => (
                Date: paymentEvaluations[payment.PaymentId].CollectionDate!.Value,
                Amount: payment.Amount))
            .ToList();
        var expenseSummary = await _unitOfWork.ExpensesRepository.GetDashboardSummaryAsync(
            firstCurrentMonth,
            overviewTo,
            cancellationToken);
        var trendExpenseAmounts = await _unitOfWork.ExpensesRepository.GetDashboardTrendAsync(
            trendFrom,
            trendTo,
            cancellationToken);
        var recentExpenseRows = await _unitOfWork.ExpensesRepository.GetDashboardRecentAsync(
            5,
            cancellationToken);

        var collectedThisMonth = overviewPayments
            .Where(payment => payment.Date >= firstCurrentMonth && payment.Date < overviewTo)
            .Sum(payment => payment.Amount);
        var occupancyRate = occupancy.Total == 0
            ? 0
            : occupancy.Occupied * 100m / occupancy.Total;

        var revenueAmounts = Enumerable.Range(0, 7)
            .Select(offset => new DateTime(today.Year, today.Month, 1).AddMonths(offset - 6))
            .Select(month => new
            {
                Month = month,
                Amount = overviewPayments.Where(payment => payment.Date.Year == month.Year
                                                   && payment.Date.Month == month.Month)
                    .Sum(payment => payment.Amount)
            })
            .ToList();
        var maximumRevenue = revenueAmounts.Count == 0 ? 0 : revenueAmounts.Max(point => point.Amount);
        var revenue = revenueAmounts.Select(point => new DashboardRevenuePointModel(
                point.Month.ToString("MMM"),
                maximumRevenue <= 0 ? 0 : (int)Math.Round(point.Amount / maximumRevenue * 100),
                $"AED {point.Amount:N2}",
                point.Amount))
            .ToList();

        var expenseTrend = BuildExpenseTrend(trendPeriod, buckets, trendTo, trendPayments, trendExpenseAmounts);

        var recentExpenses = recentExpenseRows
            .Select(expense =>
            {
                var status = ExpenseReportingPresentation.Resolve(
                    expense.IsDone,
                    expense.HasPaymentPosting,
                    expense.HasReversalPosting);
                return new DashboardRecentExpenseModel(
                    expense.ExpenseId,
                    string.IsNullOrWhiteSpace(expense.Description) ? "No description" : expense.Description,
                    expense.SupplierName,
                    expense.SourceReference,
                    expense.SourceType,
                    $"AED {expense.Amount:N2}",
                    expense.Date.ToString("dd MMM yyyy"),
                    ExpenseReportingPresentation.Label(status),
                    ExpenseReportingPresentation.BadgeVariant(status),
                    string.IsNullOrWhiteSpace(expense.BankAccountName)
                        ? status == ExpenseReportingStatus.Paid
                            ? "Account unavailable"
                            : "Not selected"
                        : expense.BankAccountName);
            })
            .ToList();

        return new DashboardPageViewModel(
            displayName,
            DashboardNavigation.Create("Dashboard"),
            [
                new DashboardStatCardModel("Total Properties", projectCount.ToString("N0"), "building", "bg-blue-100 text-blue-700", Controller: "Project", Action: "Index"),
                new DashboardStatCardModel("Occupied Units", occupancy.Occupied.ToString("N0"), "users", "bg-emerald-100 text-emerald-700", $"{occupancyRate:N1}%", Controller: "Unit", Action: "Index"),
                new DashboardStatCardModel("Active Contracts", activeContracts.ToString("N0"), "document", "bg-violet-100 text-violet-700", Controller: "Contract", Action: "Index"),
                new DashboardStatCardModel("Monthly Revenue", $"AED {collectedThisMonth:N2}", "wallet", "bg-amber-100 text-amber-700", Controller: "Payment", Action: "Index")
            ],
            new DashboardOccupancyModel(
                occupancy.Total,
                occupancy.Occupied,
                occupancy.Vacant,
                0,
                Expenses: expenseSummary.TotalAmount),
            revenue,
            [],
            new DashboardExpenseSummaryModel(
                expenseSummary.TotalAmount,
                expenseSummary.CurrentMonthAmount,
                expenseSummary.PendingAmount,
                expenseSummary.RecordCount),
            expenseTrend,
            recentExpenses)
        {
            UpcomingExpenses = new DashboardUpcomingExpensesModel(today,
                await _unitOfWork.ExpensesRepository.GetDashboardUpcomingAsync(today, cancellationToken)),
            ContractExpiry = expiryRows.Select(contract => new DashboardContractExpiryModel(
                contract.ContractId,
                $"{contract.ProjectName} / Unit {contract.UnitName}",
                contract.TenantName,
                contract.EndDate.Date,
                (contract.EndDate.Date - today).Days)).ToList(),
            ChequeSummaries = await _unitOfWork.ChequeRepository.GetDashboardSummaryAsync(today, cancellationToken)
        };
    }

    public async Task<DashboardExpenseTrendModel> GetExpenseTrendAsync(
        DateTime asOfDate,
        DashboardTrendPeriod trendPeriod = DashboardTrendPeriod.Year,
        CancellationToken cancellationToken = default)
    {
        var today = asOfDate.Date;
        var (trendFrom, trendTo, buckets) = BuildTrendBuckets(today, trendPeriod);

        var trendCandidates = await _unitOfWork.PaymentRepository.GetDashboardRevenueCandidatesAsync(
            trendFrom,
            trendTo,
            cancellationToken);
        var paymentEvaluations = await _financialCollectionEvaluator.EvaluateManyAsync(
            trendCandidates.Select(payment => payment.PaymentId).Distinct().ToArray(),
            cancellationToken);
        var trendPayments = trendCandidates
            .Where(payment => paymentEvaluations.TryGetValue(payment.PaymentId, out var evaluation)
                              && evaluation.Status == FinancialCollectionStatus.Collected
                              && evaluation.CollectionDate.HasValue
                              && evaluation.CollectionDate.Value >= trendFrom
                              && evaluation.CollectionDate.Value < trendTo)
            .Select(payment => (
                Date: paymentEvaluations[payment.PaymentId].CollectionDate!.Value,
                Amount: payment.Amount))
            .ToList();
        var trendExpenseAmounts = await _unitOfWork.ExpensesRepository.GetDashboardTrendAsync(
            trendFrom,
            trendTo,
            cancellationToken);

        return BuildExpenseTrend(trendPeriod, buckets, trendTo, trendPayments, trendExpenseAmounts);
    }

    private static (DateTime From, DateTime To, IReadOnlyList<DateTime> Buckets) BuildTrendBuckets(
        DateTime today,
        DashboardTrendPeriod period)
    {
        return period switch
        {
            DashboardTrendPeriod.FiveYears => (
                new DateTime(today.Year - 4, 1, 1),
                new DateTime(today.Year + 1, 1, 1),
                Enumerable.Range(0, 5).Select(offset => new DateTime(today.Year - 4 + offset, 1, 1)).ToList()),
            DashboardTrendPeriod.Year => (
                new DateTime(today.Year, 1, 1),
                new DateTime(today.Year + 1, 1, 1),
                Enumerable.Range(0, 12).Select(offset => new DateTime(today.Year, 1, 1).AddMonths(offset)).ToList()),
            DashboardTrendPeriod.Month => (
                new DateTime(today.Year, today.Month, 1),
                new DateTime(today.Year, today.Month, 1).AddMonths(1),
                Enumerable.Range(0, DateTime.DaysInMonth(today.Year, today.Month))
                    .Select(offset => new DateTime(today.Year, today.Month, 1).AddDays(offset))
                    .ToList()),
            DashboardTrendPeriod.Week => BuildWeekBuckets(today),
            DashboardTrendPeriod.Day => (
                today,
                today.AddDays(1),
                Enumerable.Range(0, 6).Select(offset => today.AddHours(offset * 4)).ToList()),
            _ => BuildWeekBuckets(today)
        };

        static (DateTime From, DateTime To, IReadOnlyList<DateTime> Buckets) BuildWeekBuckets(DateTime today)
        {
            var daysSinceMonday = ((int)today.DayOfWeek + 6) % 7;
            var monday = today.AddDays(-daysSinceMonday);
            return (
                monday,
                monday.AddDays(7),
                Enumerable.Range(0, 7).Select(offset => monday.AddDays(offset)).ToList());
        }
    }

    private static DashboardExpenseTrendModel BuildExpenseTrend(
        DashboardTrendPeriod period,
        IReadOnlyList<DateTime> buckets,
        DateTime trendTo,
        IReadOnlyList<(DateTime Date, decimal Amount)> payments,
        IReadOnlyList<ViewModels.Dashboard.DashboardExpenseAmountRow> expenses)
    {
        var boundaries = buckets.Concat([trendTo]).ToList();
        var points = new List<DashboardExpenseTrendPointModel>();
        decimal maxValue = 0m;

        for (var index = 0; index < buckets.Count; index++)
        {
            var bucket = buckets[index];
            var nextBoundary = boundaries[index + 1];
            var revenue = payments
                .Where(payment => payment.Date >= bucket && payment.Date < nextBoundary)
                .Sum(payment => payment.Amount);
            var expenseTotal = expenses
                .Where(expense => expense.Date >= bucket && expense.Date < nextBoundary)
                .Sum(expense => expense.Amount);
            maxValue = Math.Max(maxValue, Math.Max(revenue, expenseTotal));
            points.Add(new DashboardExpenseTrendPointModel(
                FormatLabel(period, bucket),
                revenue,
                expenseTotal,
                0,
                0));
        }

        if (maxValue > 0m)
        {
            for (var index = 0; index < points.Count; index++)
            {
                var point = points[index];
                points[index] = point with
                {
                    RevenueValue = (int)Math.Round(point.Revenue / maxValue * 100),
                    ExpenseValue = (int)Math.Round(point.Expenses / maxValue * 100)
                };
            }
        }

        return new DashboardExpenseTrendModel(period, points);

        static string FormatLabel(DashboardTrendPeriod period, DateTime bucket) => period switch
        {
            DashboardTrendPeriod.FiveYears => bucket.ToString("yyyy"),
            DashboardTrendPeriod.Year => bucket.ToString("MMM"),
            DashboardTrendPeriod.Month => bucket.ToString("dd"),
            DashboardTrendPeriod.Week => bucket.ToString("ddd"),
            DashboardTrendPeriod.Day => bucket.ToString("HH:mm"),
            _ => bucket.ToString("MMM")
        };
    }
}
