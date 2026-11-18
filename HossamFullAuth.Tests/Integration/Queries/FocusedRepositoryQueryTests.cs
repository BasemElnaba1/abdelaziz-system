using HossamFullAuth.Models.Enums;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;

namespace HossamFullAuth.Tests.Integration.Queries;

public sealed class FocusedRepositoryQueryTests
{
    [Fact]
    public async Task UnitsByProject_ReturnsOnlyActiveUnitsForRequestedProject()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var projectA = TestDataBuilder.Project("Query A");
        var projectB = TestDataBuilder.Project("Query B");
        database.Context.Projects.AddRange(projectA, projectB);
        await database.Context.SaveChangesAsync();
        var active = TestDataBuilder.Unit(projectA.Id, "A-active");
        var deleted = TestDataBuilder.Unit(projectA.Id, "A-deleted");
        deleted.IsDeleted = true;
        var other = TestDataBuilder.Unit(projectB.Id, "B-active");
        database.Context.Units.AddRange(active, deleted, other);
        await database.Context.SaveChangesAsync();

        var result = database.UnitOfWork.UnitRepository.GetAllUnitbyProjectId(projectA.Id).ToList();

        Assert.Single(result);
        Assert.Equal(active.Id, result[0].Id);
    }

    [Fact]
    public async Task ReceivedPaymentsForProjects_EnforcesProjectStateAndSoftDeleteFilters()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var projectA = TestDataBuilder.Project("Payment Query A");
        var projectB = TestDataBuilder.Project("Payment Query B");
        var tenant = TestDataBuilder.Tenant("query");
        var deposit = TestDataBuilder.Deposit();
        database.Context.AddRange(projectA, projectB, tenant, deposit);
        await database.Context.SaveChangesAsync();
        var unitA = TestDataBuilder.Unit(projectA.Id, "QA");
        var unitB = TestDataBuilder.Unit(projectB.Id, "QB");
        database.Context.Units.AddRange(unitA, unitB);
        await database.Context.SaveChangesAsync();
        var contractA = TestDataBuilder.Contract(
            unitA.Id, tenant.Id, deposit.Id,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
        var contractB = TestDataBuilder.Contract(
            unitB.Id, tenant.Id, deposit.Id,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
        database.Context.Contracts.AddRange(contractA, contractB);
        await database.Context.SaveChangesAsync();
        var included = TestDataBuilder.Payment(contractA.Id, 100, new DateTime(2026, 2, 1));
        var pending = TestDataBuilder.Payment(
            contractA.Id, 200, new DateTime(2026, 3, 1), State.PendingPayment);
        var deleted = TestDataBuilder.Payment(contractA.Id, 300, new DateTime(2026, 4, 1));
        deleted.IsDeleted = true;
        var otherProject = TestDataBuilder.Payment(contractB.Id, 400, new DateTime(2026, 5, 1));
        database.Context.Payments.AddRange(included, pending, deleted, otherProject);
        await database.Context.SaveChangesAsync();

        var result = await database.UnitOfWork.PaymentRepository
            .GetReceivedPaymentsForProjectsAsync([projectA.Id]);

        Assert.Single(result);
        Assert.Equal(included.Id, result[0].Id);
    }
}
