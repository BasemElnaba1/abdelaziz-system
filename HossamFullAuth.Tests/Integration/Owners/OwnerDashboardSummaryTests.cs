using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Owner;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace HossamFullAuth.Tests.Integration.Owners;

public sealed class OwnerDashboardSummaryTests
{
    [Fact]
    public async Task Summary_UsesOnlyAuthenticatedOwnersProjectsAndExistingStatuses()
    {
        using var factory = new CustomWebApplicationFactory();
        const string ownerUserId = "summary-owner";
        const string otherUserId = "summary-other-owner";

        await factory.WithDbContextAsync(async context =>
        {
            await TestDataBuilder.SeedAuditUserAsync(context);
            context.Users.AddRange(
                TestDataBuilder.User(ownerUserId, "summary-owner@example.test"),
                TestDataBuilder.User(otherUserId, "summary-other@example.test"));
            await context.SaveChangesAsync();

            var owner = TestDataBuilder.Owner(ownerUserId, "Summary Owner");
            var otherOwner = TestDataBuilder.Owner(otherUserId, "Other Summary Owner");
            var project = TestDataBuilder.Project("Owner Project");
            var otherProject = TestDataBuilder.Project("Other Project");
            context.AddRange(owner, otherOwner, project, otherProject);
            await context.SaveChangesAsync();

            context.ProjectOwners.AddRange(
                new ProjectOwner { OwnerId = owner.Id, ProjectId = project.Id, OwnershipPercentage = 100 },
                new ProjectOwner { OwnerId = otherOwner.Id, ProjectId = otherProject.Id, OwnershipPercentage = 100 });
            var vacantUnit = TestDataBuilder.Unit(project.Id, "Vacant", UnitState.Vacant);
            var occupiedUnit = TestDataBuilder.Unit(project.Id, "Occupied", UnitState.Occupied);
            var otherVacantUnit = TestDataBuilder.Unit(otherProject.Id, "Other Vacant", UnitState.Vacant);
            context.Units.AddRange(vacantUnit, occupiedUnit, otherVacantUnit);
            var tenant = TestDataBuilder.Tenant("summary");
            var otherTenant = TestDataBuilder.Tenant("other-summary");
            context.Tenants.AddRange(tenant, otherTenant);
            await context.SaveChangesAsync();

            var returnedDepositCheque = ReturnedCheque("DEP-RETURNED");
            var expiredDeposit = TestDataBuilder.Audit(new Deposit
            {
                DepositType = DepositType.Cheque,
                Cheque = returnedDepositCheque
            });
            var activeDeposit = TestDataBuilder.Deposit();
            var otherDeposit = TestDataBuilder.Deposit();
            context.Deposits.AddRange(expiredDeposit, activeDeposit, otherDeposit);
            await context.SaveChangesAsync();

            var expiredContract = TestDataBuilder.Contract(
                vacantUnit.Id, tenant.Id, expiredDeposit.Id,
                DateTime.Today.AddYears(-1), DateTime.Today.AddDays(-1));
            var activeContract = TestDataBuilder.Contract(
                occupiedUnit.Id, tenant.Id, activeDeposit.Id,
                DateTime.Today.AddMonths(-1), DateTime.Today.AddMonths(11));
            var otherExpiredContract = TestDataBuilder.Contract(
                otherVacantUnit.Id, otherTenant.Id, otherDeposit.Id,
                DateTime.Today.AddYears(-1), DateTime.Today.AddDays(-1));
            context.Contracts.AddRange(expiredContract, activeContract, otherExpiredContract);
            await context.SaveChangesAsync();

            var returnedPaymentCheque = ReturnedCheque("PAY-RETURNED");
            var ownerPayment = TestDataBuilder.Payment(
                activeContract.Id, 1_000, DateTime.Today, State.BouncePayment);
            ownerPayment.TypeOfPayment = TypeOfPayment.Cheque;
            ownerPayment.Cash = null!;
            ownerPayment.Chqeue = returnedPaymentCheque;

            var otherReturnedCheque = ReturnedCheque("OTHER-RETURNED");
            var otherPayment = TestDataBuilder.Payment(
                otherExpiredContract.Id, 1_000, DateTime.Today, State.BouncePayment);
            otherPayment.TypeOfPayment = TypeOfPayment.Cheque;
            otherPayment.Cash = null!;
            otherPayment.Chqeue = otherReturnedCheque;
            context.Payments.AddRange(ownerPayment, otherPayment);
            await context.SaveChangesAsync();
        });

        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IOwnerManagerService>();

        var dashboard = await service.GetPortalDashboard(ownerUserId);

        Assert.NotNull(dashboard);
        Assert.Equal(1, dashboard.VacantUnits);
        Assert.Equal(2, dashboard.ReturnedCheques);
        Assert.Equal(1, dashboard.ExpiredContracts);

        using var client = factory.CreateAuthenticatedClient(ownerUserId, HossamFullAuth.Security.ApplicationRoles.Owner);
        var html = await client.GetStringAsync("/OwnerDashboard");

        Assert.Contains("Vacant Units", html);
        Assert.Contains("Returned Cheques", html);
        Assert.Contains("Expired Contracts", html);
        Assert.DoesNotContain("Monthly Income", html);
    }

    private static Cheque ReturnedCheque(string number) => TestDataBuilder.Audit(new Cheque
    {
        BankName = "Test Bank",
        ChequeNo = number,
        ReceivedDate = DateTime.Today.AddDays(-10),
        Amount = 1_000,
        CopyAtt = string.Empty,
        DateOfCollectAtt = string.Empty,
        BankStateAtt = string.Empty,
        Status = ChequeStatus.Returned,
        DateInsideAccount = DateTime.Today.AddDays(-2),
        ReturnReason = "Insufficient funds",
        ReturnedDate = DateTime.Today
    });
}
