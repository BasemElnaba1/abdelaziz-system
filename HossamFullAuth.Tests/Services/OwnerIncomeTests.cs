using HossamFullAuth.Models.Entities;
using HossamFullAuth.Services.Owner;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;

namespace HossamFullAuth.Tests.Services;

public sealed class OwnerIncomeTests
{
    [Fact]
    public async Task JointOwnership_AllocatesSixtyFortyWithoutDuplicateIncome()
    {
        await using var scenario = await OwnerIncomeScenario.CreateAsync(60, 40, 100_000);
        var service = scenario.CreateService();

        var ownerA = await service.GetOwnerIncomeAsync(scenario.OwnerAUserId);
        var ownerB = await service.GetOwnerIncomeAsync(scenario.OwnerBUserId);

        Assert.Equal(60_000, ownerA.TotalOwnerIncomeShare);
        Assert.Equal(40_000, ownerB.TotalOwnerIncomeShare);
        Assert.Single(ownerA.Payments);
        Assert.Single(ownerB.Payments);
    }

    [Fact]
    public async Task OwnershipPercentageChange_ChangesCalculatedShare()
    {
        await using var scenario = await OwnerIncomeScenario.CreateAsync(60, 40, 100_000);
        var ownership = scenario.Database.Context.ProjectOwners.Single(item =>
            item.ProjectId == scenario.ProjectId && item.OwnerId == scenario.OwnerAId);
        ownership.OwnershipPercentage = 70;
        await scenario.Database.Context.SaveChangesAsync();

        var income = await scenario.CreateService().GetOwnerIncomeAsync(scenario.OwnerAUserId);

        Assert.Equal(70_000, income.TotalOwnerIncomeShare);
    }

    [Fact]
    public async Task Owner_DoesNotReceiveIncomeFromUnrelatedProject()
    {
        await using var scenario = await OwnerIncomeScenario.CreateAsync(60, 40, 100_000);
        var unrelatedProject = TestDataBuilder.Project("Unrelated");
        scenario.Database.Context.Projects.Add(unrelatedProject);
        await scenario.Database.Context.SaveChangesAsync();
        var unrelatedUnit = TestDataBuilder.Unit(unrelatedProject.Id, "OTHER-1");
        scenario.Database.Context.Units.Add(unrelatedUnit);
        await scenario.Database.Context.SaveChangesAsync();
        var unrelatedContract = TestDataBuilder.Contract(
            unrelatedUnit.Id,
            scenario.TenantId,
            scenario.DepositId,
            new DateTime(2026, 1, 1),
            new DateTime(2026, 12, 31));
        scenario.Database.Context.Contracts.Add(unrelatedContract);
        await scenario.Database.Context.SaveChangesAsync();
        scenario.Database.Context.Payments.Add(TestDataBuilder.Payment(
            unrelatedContract.Id, 900_000, new DateTime(2026, 5, 1)));
        await scenario.Database.Context.SaveChangesAsync();

        var income = await scenario.CreateService().GetOwnerIncomeAsync(scenario.OwnerAUserId);

        Assert.Equal(60_000, income.TotalOwnerIncomeShare);
        Assert.DoesNotContain(income.Payments, payment => payment.ProjectId == unrelatedProject.Id);
    }

    private sealed class OwnerIncomeScenario : IAsyncDisposable
    {
        private OwnerIncomeScenario(
            SqliteTestDatabase database,
            string ownerAUserId,
            string ownerBUserId,
            int ownerAId,
            int projectId,
            int tenantId,
            int depositId)
        {
            Database = database;
            OwnerAUserId = ownerAUserId;
            OwnerBUserId = ownerBUserId;
            OwnerAId = ownerAId;
            ProjectId = projectId;
            TenantId = tenantId;
            DepositId = depositId;
        }

        public SqliteTestDatabase Database { get; }
        public string OwnerAUserId { get; }
        public string OwnerBUserId { get; }
        public int OwnerAId { get; }
        public int ProjectId { get; }
        public int TenantId { get; }
        public int DepositId { get; }

        public OwnerIncomeService CreateService() => new(
            Database.UnitOfWork,
            new PaymentFinancialCollectionEvaluator(Database.Context));

        public static async Task<OwnerIncomeScenario> CreateAsync(
            decimal ownerAPercentage,
            decimal ownerBPercentage,
            decimal paymentAmount)
        {
            var database = await SqliteTestDatabase.CreateAsync();
            await TestDataBuilder.SeedAuditUserAsync(database.Context);
            var ownerAUser = TestDataBuilder.User("income-owner-a", "income-a@example.test");
            var ownerBUser = TestDataBuilder.User("income-owner-b", "income-b@example.test");
            database.Context.Users.AddRange(ownerAUser, ownerBUser);
            await database.Context.SaveChangesAsync();
            var ownerA = TestDataBuilder.Owner(ownerAUser.Id, "Income Owner A");
            var ownerB = TestDataBuilder.Owner(ownerBUser.Id, "Income Owner B");
            var project = TestDataBuilder.Project("Income Project");
            var tenant = TestDataBuilder.Tenant("income");
            var deposit = TestDataBuilder.Deposit();
            database.Context.AddRange(ownerA, ownerB, project, tenant, deposit);
            await database.Context.SaveChangesAsync();
            database.Context.ProjectOwners.AddRange(
                new ProjectOwner
                {
                    OwnerId = ownerA.Id,
                    ProjectId = project.Id,
                    OwnershipPercentage = ownerAPercentage
                },
                new ProjectOwner
                {
                    OwnerId = ownerB.Id,
                    ProjectId = project.Id,
                    OwnershipPercentage = ownerBPercentage
                });
            var unit = TestDataBuilder.Unit(project.Id, "INCOME-1");
            database.Context.Units.Add(unit);
            await database.Context.SaveChangesAsync();
            var contract = TestDataBuilder.Contract(
                unit.Id, tenant.Id, deposit.Id,
                new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            database.Context.Contracts.Add(contract);
            await database.Context.SaveChangesAsync();
            database.Context.Payments.Add(TestDataBuilder.Payment(
                contract.Id, paymentAmount, new DateTime(2026, 6, 1)));
            await database.Context.SaveChangesAsync();

            return new OwnerIncomeScenario(
                database, ownerAUser.Id, ownerBUser.Id, ownerA.Id, project.Id, tenant.Id, deposit.Id);
        }

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}
