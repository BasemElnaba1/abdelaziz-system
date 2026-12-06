using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.ChequeWithOutDate;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Deposit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HossamFullAuth.Tests.Integration.Contracts;

public sealed class ContractMultiUnitCreateTests
{
    [Fact]
    public async Task CreateContract_WithAdditionalVacantUnits_LinksMultiUnitsAndMarksAllOccupied()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);

        var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Multi Owner");
        var account = TestDataBuilder.Audit(new BankAccounts { AccountName = "Multi Account", AccountValue = 10_000m });
        database.Context.AddRange(owner, account);
        await database.Context.SaveChangesAsync();

        var project = TestDataBuilder.Project("Multi Tower");
        project.OwnerId = owner.Id;
        project.BankAccountsId = account.Id;
        var tenant = TestDataBuilder.Tenant("multi-tenant");
        database.Context.AddRange(project, tenant);
        await database.Context.SaveChangesAsync();

        var unit1 = TestDataBuilder.Unit(project.Id, "U-101", UnitState.Vacant);
        var unit2 = TestDataBuilder.Unit(project.Id, "U-102", UnitState.Vacant);
        var unit3 = TestDataBuilder.Unit(project.Id, "U-103", UnitState.Vacant);
        database.Context.AddRange(unit1, unit2, unit3);
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();

        var service = CreateService(database);
        var model = BuildCreateModel(tenant.Id, unit1.Id, [unit2.Id, unit3.Id]);
        var result = service.CreateContract(model, BuildSchedule());

        Assert.True(result.Succeeded, string.Join("; ", result.Errors.Select(e => e.Message)));
        Assert.True(result.ContractId.HasValue);

        database.Context.ChangeTracker.Clear();
        var units = await database.Context.Units.AsNoTracking()
            .Where(u => u.Id == unit1.Id || u.Id == unit2.Id || u.Id == unit3.Id)
            .ToListAsync();
        Assert.All(units, u => Assert.Equal(UnitState.Occupied, u.State));

        var multiUnits = await database.Context.MultiUnits.AsNoTracking()
            .Where(m => !m.IsDeleted && m.ContractId == result.ContractId.Value)
            .OrderBy(m => m.UnitId)
            .ToListAsync();
        Assert.Equal([unit2.Id, unit3.Id], multiUnits.Select(m => m.UnitId).ToArray());

        var histories = await database.Context.UnitHistories.AsNoTracking()
            .Where(h => !h.IsDeleted && h.State == UnitState.Occupied)
            .ToListAsync();
        Assert.Equal(3, histories.Count);

        var loaded = service.Get(result.ContractId.Value);
        Assert.NotNull(loaded);
        Assert.Equal(2, loaded.AdditionalUnits.Count);
        Assert.Contains(loaded.AdditionalUnits, u => u.Id == unit2.Id && u.Name == "U-102");
        Assert.Contains(loaded.AdditionalUnits, u => u.Id == unit3.Id && u.Name == "U-103");
    }

    [Fact]
    public async Task CreateContract_WithOccupiedOrDifferentPropertyAdditionalUnit_FailsAtomically()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);

        var owner = TestDataBuilder.Owner(TestDataBuilder.AuditUserId, "Multi Owner 2");
        var account = TestDataBuilder.Audit(new BankAccounts { AccountName = "Multi Account 2", AccountValue = 10_000m });
        database.Context.AddRange(owner, account);
        await database.Context.SaveChangesAsync();

        var projectA = TestDataBuilder.Project("Tower A");
        projectA.OwnerId = owner.Id;
        projectA.BankAccountsId = account.Id;
        var projectB = TestDataBuilder.Project("Tower B");
        projectB.OwnerId = owner.Id;
        projectB.BankAccountsId = account.Id;
        var tenant = TestDataBuilder.Tenant("multi-tenant-2");
        database.Context.AddRange(projectA, projectB, tenant);
        await database.Context.SaveChangesAsync();

        var unitA1 = TestDataBuilder.Unit(projectA.Id, "A-101", UnitState.Vacant);
        var unitAOccupied = TestDataBuilder.Unit(projectA.Id, "A-102", UnitState.Occupied);
        var unitB1 = TestDataBuilder.Unit(projectB.Id, "B-101", UnitState.Vacant);
        database.Context.AddRange(unitA1, unitAOccupied, unitB1);
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();

        var service = CreateService(database);

        var occupiedResult = service.CreateContract(
            BuildCreateModel(tenant.Id, unitA1.Id, [unitAOccupied.Id]),
            BuildSchedule());
        Assert.False(occupiedResult.Succeeded);

        var crossPropertyResult = service.CreateContract(
            BuildCreateModel(tenant.Id, unitA1.Id, [unitB1.Id]),
            BuildSchedule());
        Assert.False(crossPropertyResult.Succeeded);

        var duplicatePrimaryResult = service.CreateContract(
            BuildCreateModel(tenant.Id, unitA1.Id, [unitA1.Id]),
            BuildSchedule());
        Assert.False(duplicatePrimaryResult.Succeeded);

        database.Context.ChangeTracker.Clear();
        Assert.Empty(await database.Context.Contracts.AsNoTracking().ToListAsync());
        Assert.Empty(await database.Context.MultiUnits.AsNoTracking().ToListAsync());
        Assert.Equal(UnitState.Vacant, (await database.Context.Units.AsNoTracking().SingleAsync(u => u.Id == unitA1.Id)).State);
    }

    private static ContractManagerService CreateService(SqliteTestDatabase database) =>
        new(
            database.UnitOfWork,
            new StubTaxPaymentManager(),
            new FakeFileStorageService(),
            NullLogger<ContractManagerService>.Instance,
            new FixedCurrentUser(),
            new FakeEmailService(),
            new ContractScheduleService(database.UnitOfWork));

    private static CreateContractViewModel BuildCreateModel(int tenantId, int primaryUnitId, List<int> additionalUnitIds) =>
        new()
        {
            CreateDate = new DateTime(2026, 9, 1),
            StartDate = new DateTime(2026, 9, 1),
            EndDate = new DateTime(2027, 8, 31),
            TenantId = tenantId,
            UnitId = primaryUnitId,
            AdditionalUnitIds = additionalUnitIds,
            ContractAmount = 24_000m,
            TawtheeqNo = "TAW-MULTI-001",
            NoOfPayments = 1,
            TypeOfPayment = TypeOfPayment.Cash,
            HossamFullAuthTaxes = HossamFullAuthTaxes.NoTaxes,
            Deposit = new ViewDepositViewModel
            {
                DepositType = DepositType.ChequeWithOutDate,
                ChequeWithOutDate = new ViewChequeWithOutDateViewModel { Amount = 2_000m }
            }
        };

    private static ContractPaymentScheduleSubmission BuildSchedule() =>
        new(
            ["0"],
            ["2026-09-01"],
            ["24000"],
            ["1"],
            [State.PendingPayment.ToString()],
            [],
            []);
}
