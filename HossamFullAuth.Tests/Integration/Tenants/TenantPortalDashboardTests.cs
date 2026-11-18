using System.Net;
using HossamFullAuth.Models;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Tenants;

public sealed class TenantPortalDashboardTests
{
    [Fact]
    public async Task ApprovedTenant_DashboardShowsOwnedFinancialSummaryChequeAndSeparateDeposit()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedDashboardScenarioAsync(factory);
        using var client = factory.CreateAuthenticatedClient(scenario.UserId, ApplicationRoles.User);

        var response = await client.GetAsync("/TenantPortal");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(scenario.TenantName, body);
        Assert.Contains("Current Property", body);
        Assert.Contains("Current Unit", body);
        Assert.Contains("CURRENT-101", body);
        Assert.Contains("Rent paid", body);
        Assert.Contains("AED 4,000.00", body);
        Assert.Contains("AED 8,000.00", body);
        Assert.Contains(scenario.NextDueDate.ToString("dd MMM yyyy"), body);
        Assert.Contains("Returned", body);
        Assert.Contains("Insufficient funds", body);
        Assert.Contains("Refundable Security Deposit", body);
        Assert.Contains("AED 1,500.00", body);
        Assert.DoesNotContain("Other Tenant Property", body);
        Assert.DoesNotContain("AED 999.00", body);
    }

    [Fact]
    public async Task HistoricalContractSelection_DoesNotMixCurrentContractPayments()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedDashboardScenarioAsync(factory);
        using var client = factory.CreateAuthenticatedClient(scenario.UserId, ApplicationRoles.User);

        var response = await client.GetAsync($"/TenantPortal?contractId={scenario.HistoricalContractId}");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("HISTORY-100", body);
        Assert.Contains("AED 777.00", body);
        Assert.DoesNotContain("AED 4,000.00", body);
        Assert.DoesNotContain("Insufficient funds", body);
    }

    [Fact]
    public async Task TenantCannotOpenAnotherTenantsContractPaymentOrChequeData()
    {
        using var factory = new CustomWebApplicationFactory();
        var scenario = await SeedDashboardScenarioAsync(factory);
        using var client = factory.CreateAuthenticatedClient(scenario.UserId, ApplicationRoles.User);

        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/TenantPortal?contractId={scenario.OtherContractId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/TenantPortal/ContractDetails/{scenario.OtherContractId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/TenantPortal/Payments?contractId={scenario.OtherContractId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/TenantPortal/Cheques?contractId={scenario.OtherContractId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.GetAsync($"/Payment/GetPayment/{scenario.OtherPaymentId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.GetAsync($"/Cheque/Details/{scenario.OtherChequeId}")).StatusCode);
    }

    [Fact]
    public async Task LinkedTenantWithoutContracts_GetsSafeEmptyDashboard()
    {
        using var factory = new CustomWebApplicationFactory();
        const string userId = "tenant-dashboard-empty";
        await CreateIdentityUserAsync(factory, userId);
        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var tenant = TestDataBuilder.Tenant("dashboard-empty");
            tenant.ApplicationUserId = userId;
            context.Tenants.Add(tenant);
            await context.SaveChangesAsync();
        });
        using var client = factory.CreateAuthenticatedClient(userId, ApplicationRoles.User);

        var response = await client.GetAsync("/TenantPortal");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no contract is currently available", body, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<DashboardScenario> SeedDashboardScenarioAsync(CustomWebApplicationFactory factory)
    {
        const string userId = "tenant-dashboard-user";
        const string otherUserId = "tenant-dashboard-other";
        await CreateIdentityUserAsync(factory, userId);
        await CreateIdentityUserAsync(factory, otherUserId);
        var result = new DashboardScenario(userId);

        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            var currentProject = TestDataBuilder.Project("Current Property");
            var historyProject = TestDataBuilder.Project("Historical Property");
            var otherProject = TestDataBuilder.Project("Other Tenant Property");
            context.Projects.AddRange(currentProject, historyProject, otherProject);
            await context.SaveChangesAsync();

            var currentUnit = TestDataBuilder.Unit(currentProject.Id, "Current Unit");
            var historyUnit = TestDataBuilder.Unit(historyProject.Id, "Historical Unit");
            var otherUnit = TestDataBuilder.Unit(otherProject.Id, "Other Tenant Unit");
            var tenant = TestDataBuilder.Tenant("dashboard");
            tenant.ApplicationUserId = userId;
            var otherTenant = TestDataBuilder.Tenant("dashboard-other");
            otherTenant.ApplicationUserId = otherUserId;
            context.AddRange(currentUnit, historyUnit, otherUnit, tenant, otherTenant);
            await context.SaveChangesAsync();

            var currentDeposit = TestDataBuilder.Deposit(1_500m);
            var historyDeposit = TestDataBuilder.Deposit(700m);
            var otherDeposit = TestDataBuilder.Deposit(900m);
            context.Deposits.AddRange(currentDeposit, historyDeposit, otherDeposit);
            await context.SaveChangesAsync();

            var currentContract = TestDataBuilder.Contract(
                currentUnit.Id, tenant.Id, currentDeposit.Id,
                DateTime.Today.AddMonths(-2), DateTime.Today.AddMonths(10), 12_000m);
            currentContract.TawtheeqNo = "CURRENT-101";
            currentContract.NoOfPayments = 3;
            var historicalContract = TestDataBuilder.Contract(
                historyUnit.Id, tenant.Id, historyDeposit.Id,
                DateTime.Today.AddYears(-2), DateTime.Today.AddYears(-1), 777m);
            historicalContract.TawtheeqNo = "HISTORY-100";
            historicalContract.ContractState = ContractState.Close;
            var otherContract = TestDataBuilder.Contract(
                otherUnit.Id, otherTenant.Id, otherDeposit.Id,
                DateTime.Today.AddMonths(-1), DateTime.Today.AddMonths(11), 999m);
            otherContract.TawtheeqNo = "OTHER-999";
            context.Contracts.AddRange(currentContract, historicalContract, otherContract);
            await context.SaveChangesAsync();

            var collected = TestDataBuilder.Payment(
                currentContract.Id, 4_000m, DateTime.Today.AddDays(-20));
            var upcoming = PendingCashPayment(
                currentContract.Id, 4_000m, DateTime.Today.AddDays(10));
            var returnedCheque = TestDataBuilder.Audit(new Cheque
            {
                BankName = "Tenant Bank",
                ChequeNo = "RET-4000",
                Amount = 4_000m,
                ReceivedDate = DateTime.Today.AddDays(-40),
                DateInsideAccount = DateTime.Today.AddDays(-35),
                ReturnedDate = DateTime.Today.AddDays(-30),
                ReturnReason = "Insufficient funds",
                Status = ChequeStatus.Returned,
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                BankStateAtt = string.Empty
            });
            var returned = TestDataBuilder.Audit(new Payment
            {
                ContractId = currentContract.Id,
                Amount = 4_000m,
                Date = DateTime.Today.AddDays(-30),
                State = State.BouncePayment,
                Type = PaymentType.RentPayment,
                TypeOfPayment = TypeOfPayment.Cheque,
                WorkflowGeneration = PaymentWorkflowGeneration.V2,
                Chqeue = returnedCheque,
                Notes = string.Empty
            });
            var historicalPayment = TestDataBuilder.Payment(
                historicalContract.Id, 777m, historicalContract.EndDate.AddMonths(-1));
            var otherCheque = TestDataBuilder.Audit(new Cheque
            {
                BankName = "Other Bank",
                ChequeNo = "OTHER-CHEQUE",
                Amount = 999m,
                ReceivedDate = DateTime.Today,
                Status = ChequeStatus.Received,
                ReturnReason = string.Empty,
                CopyAtt = string.Empty,
                DateOfCollectAtt = string.Empty,
                BankStateAtt = string.Empty
            });
            var otherPayment = TestDataBuilder.Audit(new Payment
            {
                ContractId = otherContract.Id,
                Amount = 999m,
                Date = DateTime.Today.AddDays(15),
                State = State.PendingPayment,
                Type = PaymentType.RentPayment,
                TypeOfPayment = TypeOfPayment.Cheque,
                WorkflowGeneration = PaymentWorkflowGeneration.V2,
                Chqeue = otherCheque,
                Notes = string.Empty
            });
            context.Payments.AddRange(collected, upcoming, returned, historicalPayment, otherPayment);
            await context.SaveChangesAsync();

            result = new DashboardScenario(
                userId,
                $"{tenant.FirstName} {tenant.LastName}",
                currentContract.Id,
                historicalContract.Id,
                otherContract.Id,
                otherPayment.Id,
                otherCheque.Id,
                upcoming.Date);
        });
        return result;
    }

    private static Payment PendingCashPayment(int contractId, decimal amount, DateTime date) =>
        TestDataBuilder.Audit(new Payment
        {
            ContractId = contractId,
            Amount = amount,
            Date = date,
            State = State.PendingPayment,
            Type = PaymentType.RentPayment,
            TypeOfPayment = TypeOfPayment.Cash,
            WorkflowGeneration = PaymentWorkflowGeneration.V2,
            Notes = string.Empty
        });

    private static async Task CreateIdentityUserAsync(CustomWebApplicationFactory factory, string userId)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<Users>>();
        var user = TestDataBuilder.User(userId, $"{userId}@example.test");
        var create = await userManager.CreateAsync(user);
        Assert.True(create.Succeeded, string.Join("; ", create.Errors.Select(error => error.Description)));
        var role = await userManager.AddToRoleAsync(user, ApplicationRoles.User);
        Assert.True(role.Succeeded, string.Join("; ", role.Errors.Select(error => error.Description)));
    }

    private sealed record DashboardScenario(
        string UserId,
        string TenantName = "",
        int CurrentContractId = 0,
        int HistoricalContractId = 0,
        int OtherContractId = 0,
        int OtherPaymentId = 0,
        int OtherChequeId = 0,
        DateTime NextDueDate = default);
}
