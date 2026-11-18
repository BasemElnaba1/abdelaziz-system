using HossamFullAuth.Models.Enums;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Dashboard;

namespace HossamFullAuth.Tests.Services;

public sealed class DashboardContractExpiryTests
{
    [Fact]
    public async Task Expiry_IncludesExpiredAndFullThirtyDayWindow_InExpiryOrder()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(database.Context);
        var today = new DateTime(2026, 9, 12);
        var project = TestDataBuilder.Project();
        var tenant = TestDataBuilder.Tenant();
        var deposit = TestDataBuilder.Deposit();
        database.Context.AddRange(project, tenant, deposit);
        await database.Context.SaveChangesAsync();
        var unit = TestDataBuilder.Unit(project.Id);
        database.Context.Add(unit);
        await database.Context.SaveChangesAsync();
        foreach (var offset in new[] { 31, 30, 1, 0, -1, -90 })
        {
            database.Context.Add(TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id,
                today.AddYears(-1), today.AddDays(offset).AddHours(23)));
        }
        foreach (var state in new[] { ContractState.Close, ContractState.Terminate, ContractState.ReNew, ContractState.Case })
        {
            var contract = TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id,
                today.AddYears(-1), today.AddDays(-2));
            contract.ContractState = state;
            database.Context.Add(contract);
        }
        var deleted = TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id,
            today.AddYears(-1), today.AddDays(-3));
        deleted.IsDeleted = true;
        database.Context.Add(deleted);
        await database.Context.SaveChangesAsync();
        database.Context.ChangeTracker.Clear();

        var rows = await database.UnitOfWork.ContractRepository.GetDashboardExpiryAsync(today.AddHours(12));

        Assert.Equal(new[] { -90, -1, 0, 1, 30 }, rows.Select(row => (row.EndDate.Date - today).Days));
        Assert.All(rows, row =>
        {
            Assert.Equal(project.Name, row.ProjectName);
            Assert.Equal(unit.Name, row.UnitName);
            Assert.Equal("Tenant 1", row.TenantName);
        });
        Assert.Empty(database.Context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(-2, "Expired", "red", "2 days expired")]
    [InlineData(-1, "Expired", "red", "1 day expired")]
    [InlineData(0, "Expiring Soon", "amber", "0 days remaining")]
    [InlineData(1, "Expiring Soon", "amber", "1 day remaining")]
    [InlineData(30, "Expiring Soon", "amber", "30 days remaining")]
    public void Expiry_PresentsDateBasedStatus(int days, string status, string variant, string label)
    {
        var model = new DashboardContractExpiryModel(1, "Property / Unit", "Tenant", DateTime.Today, days);
        Assert.Equal(status, model.Status);
        Assert.Equal(variant, model.StatusVariant);
        Assert.Equal(label, model.DaysLabel);
    }
}
