using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Dashboard;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Expenses;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Dashboard;

public sealed class ExpenseReportingPresentationTests
{
    [Fact]
    public async Task DashboardAndUnitReport_UseAuthoritativeExpenseStatusesAndObligationTotals()
    {
        using var factory = new CustomWebApplicationFactory();
        var unitId = 0;
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var owner = TestDataBuilder.Owner(null!, "Reporting Owner");
            owner.ApplicationUserId = null;
            var project = TestDataBuilder.Project("Reporting Property");
            var supplier = TestDataBuilder.Supplier();
            supplier.Name = "Reporting Supplier";
            var service = TestDataBuilder.ServiceType();
            context.AddRange(owner, project, supplier, service);
            await context.SaveChangesAsync();

            var account = TestDataBuilder.Audit(new BankAccounts
            {
                AccountName = "Reporting Account",
                AccountValue = 10_000m
            });
            var unit = TestDataBuilder.Unit(project.Id, "REPORT-1");
            context.AddRange(account, unit);
            await context.SaveChangesAsync();
            unitId = unit.Id;

            var request = TestDataBuilder.Request(project.Id, unit.Id, supplier.Id, service.Id, 4);
            request.UniqueColm = "Request #REPORT-1";
            context.Requests.Add(request);
            await context.SaveChangesAsync();

            var pending = Expense(request.Id, 100m, isDone: false);
            var paid = Expense(request.Id, 200m, isDone: true);
            var reversed = Expense(request.Id, 300m, isDone: false);
            var legacyReview = Expense(request.Id, 400m, isDone: true);
            paid.BankAccountsId = account.Id;
            paid.RequiresBankAccountTransaction = true;
            reversed.RequiresBankAccountTransaction = true;
            context.Expenses.AddRange(pending, paid, reversed, legacyReview);
            await context.SaveChangesAsync();

            account.AccountValue = 9_800m;
            context.BankAccountTransactions.Add(Posting(
                account.Id, paid.Id, BankAccountTransactionType.ExpensePayment,
                BankAccountTransactionDirection.Debit, 200m, 10_000m, 9_800m));
            await context.SaveChangesAsync();

            account.AccountValue = 9_500m;
            reversed.BankAccountsId = account.Id;
            context.BankAccountTransactions.Add(Posting(
                account.Id, reversed.Id, BankAccountTransactionType.ExpensePayment,
                BankAccountTransactionDirection.Debit, 300m, 9_800m, 9_500m));
            await context.SaveChangesAsync();

            account.AccountValue = 9_800m;
            reversed.BankAccountsId = null;
            context.BankAccountTransactions.Add(Posting(
                account.Id, reversed.Id, BankAccountTransactionType.ExpenseReversal,
                BankAccountTransactionDirection.Credit, 300m, 9_500m, 9_800m));
            await context.SaveChangesAsync();
        });

        using var client = factory.CreateAuthenticatedClient(
            TestDataBuilder.AuditUserId,
            ApplicationRoles.Employee);
        using var scope = factory.Services.CreateScope();
        var dashboardModel = await scope.ServiceProvider
            .GetRequiredService<IDashboardManagerService>()
            .GetDashboardAsync("Reporting User", DateTime.Today);
        var expenseQueries = scope.ServiceProvider.GetRequiredService<IExpenseQueryService>();
        var expenseIndexModel = await expenseQueries.GetIndexAsync(new ExpenseIndexQuery());
        var dashboard = await client.GetStringAsync("/Dashboard/Index");
        var expenseIndex = await client.GetStringAsync("/Expenses");
        var unitReport = await client.GetStringAsync($"/Report/Unit/{unitId}");

        Assert.Equal(1_000m, expenseIndexModel.Summary.TotalExpenses);
        Assert.Equal(200m, expenseIndexModel.Summary.TotalPaid);
        Assert.Equal(100m, expenseIndexModel.Summary.Outstanding);
        Assert.Contains(expenseIndexModel.Expenses, expense => expense.StatusLabel == "Paid");
        Assert.Contains(expenseIndexModel.Expenses, expense => expense.StatusLabel == "Pending");
        Assert.Contains(expenseIndexModel.Expenses, expense => expense.StatusLabel == "Payment Reversed");
        Assert.Contains(expenseIndexModel.Expenses, expense => expense.StatusLabel == "Requires Review");
        Assert.Single((await expenseQueries.GetIndexAsync(new ExpenseIndexQuery
        {
            Status = ExpensePaymentStatusFilter.PaymentReversed
        })).Expenses);
        Assert.Single((await expenseQueries.GetIndexAsync(new ExpenseIndexQuery
        {
            Status = ExpensePaymentStatusFilter.RequiresReview
        })).Expenses);
        Assert.Contains("Payment Reversed", expenseIndex);
        Assert.Contains("Requires Review", expenseIndex);
        Assert.Contains("AED 200.00", expenseIndex);

        Assert.Equal(1_000m, dashboardModel.ExpenseSummary.TotalExpenses);
        Assert.Equal(1_000m, dashboardModel.ExpenseSummary.ExpensesThisMonth);
        Assert.Equal(100m, dashboardModel.ExpenseSummary.PendingExpenses);
        Assert.Contains(dashboardModel.RecentExpenses, expense => expense.Status == "Paid");
        Assert.Contains(dashboardModel.RecentExpenses, expense => expense.Status == "Payment Reversed");
        Assert.Contains(dashboardModel.RecentExpenses, expense => expense.Status == "Requires Review");
        Assert.Contains(dashboardModel.RecentExpenses, expense => expense.Status == "Pending");

        Assert.Contains("Total Recorded Expenses", dashboard);
        Assert.Contains("Recorded Expenses This Month", dashboard);
        Assert.Contains("Revenue vs Recorded Expenses", dashboard);
        Assert.Contains("AED 1,000.00", dashboard);
        Assert.Contains("Pending / Unpaid", dashboard);
        Assert.Contains("AED 100.00", dashboard);
        Assert.Contains("Payment Reversed", dashboard);
        Assert.Contains("Requires Review", dashboard);

        Assert.Contains("Payment Reversed", unitReport);
        Assert.Contains("Requires Review", unitReport);
        Assert.Contains("Request #REPORT-1", unitReport);
        Assert.DoesNotContain("href=\"/Request", unitReport, StringComparison.OrdinalIgnoreCase);
    }

    private static Models.Entities.Expenses Expense(int requestId, decimal amount, bool isDone) =>
        TestDataBuilder.Audit(new Models.Entities.Expenses
        {
            RequestId = requestId,
            Amount = amount,
            Date = DateTime.Today,
            Description = "Reporting expense",
            IsDone = isDone,
            ReceiptAtt = string.Empty,
            ApprovalAtt = string.Empty
        });

    private static BankAccountTransaction Posting(
        int accountId,
        int expenseId,
        BankAccountTransactionType type,
        BankAccountTransactionDirection direction,
        decimal amount,
        decimal balanceBefore,
        decimal balanceAfter) => TestDataBuilder.Audit(new BankAccountTransaction
    {
        BankAccountId = accountId,
        ExpenseId = expenseId,
        TransactionType = type,
        Direction = direction,
        Amount = amount,
        BalanceBefore = balanceBefore,
        BalanceAfter = balanceAfter,
        TransactionDate = DateTime.Today,
        Description = $"Expense #{expenseId} {type}"
    });
}
