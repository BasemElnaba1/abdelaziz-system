using System.Net;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Tests.Integration.Units;

public sealed class UnitContractHistoryTests
{
    [Fact]
    public async Task UnitDetails_RendersChronologicalContractHistoryAndSupportsEmptyStateAndCreatePrefill()
    {
        using var factory = new CustomWebApplicationFactory();
        int populatedUnitId = 0;
        int emptyUnitId = 0;
        int projectId = 0;
        int tenant1Id = 0;
        int tenant2Id = 0;
        int cOldId = 0, cTermId = 0, cActiveId = 0, cUpcomingId = 0;

        await factory.WithDbContextAsync(async db =>
        {
            await TestDataBuilder.SeedAuditUserAsync(db);
            var project = TestDataBuilder.Project("Palm Residences");
            var tenant1 = TestDataBuilder.Tenant("alpha");
            tenant1.FirstName = "Tariq";
            tenant1.LastName = "Zayed";
            var tenant2 = TestDataBuilder.Tenant("beta");
            tenant2.FirstName = "Huda";
            tenant2.LastName = "Nasser";
            var dep1 = TestDataBuilder.Deposit();
            var dep2 = TestDataBuilder.Deposit();
            var dep3 = TestDataBuilder.Deposit();
            var dep4 = TestDataBuilder.Deposit();
            db.AddRange(project, tenant1, tenant2, dep1, dep2, dep3, dep4);
            await db.SaveChangesAsync();

            projectId = project.Id;
            tenant1Id = tenant1.Id;
            tenant2Id = tenant2.Id;

            var populatedUnit = TestDataBuilder.Unit(project.Id, "PR-101", UnitState.Occupied);
            var emptyUnit = TestDataBuilder.Unit(project.Id, "PR-102", UnitState.Vacant);
            db.AddRange(populatedUnit, emptyUnit);
            await db.SaveChangesAsync();
            populatedUnitId = populatedUnit.Id;
            emptyUnitId = emptyUnit.Id;

            var today = DateTime.Today;

            // Insert intentionally out of order to prove backend sorts StartDate ASC
            var upcomingContract = TestDataBuilder.Contract(
                populatedUnit.Id, tenant2.Id, dep4.Id, today.AddMonths(2), today.AddMonths(14).AddDays(-1), 84_000m);
            upcomingContract.InvoiceNo = "INV-UPCOMING";
            upcomingContract.ContractState = ContractState.New;

            var expiredContract = TestDataBuilder.Contract(
                populatedUnit.Id, tenant1.Id, dep1.Id, new DateTime(2023, 1, 1), new DateTime(2023, 12, 31), 50_000m);
            expiredContract.InvoiceNo = "INV-OLD-2023";
            expiredContract.ContractState = ContractState.Close;

            var terminatedContract = TestDataBuilder.Contract(
                populatedUnit.Id, tenant1.Id, dep2.Id, new DateTime(2024, 1, 1), new DateTime(2024, 12, 31), 60_000m);
            terminatedContract.InvoiceNo = "INV-TERM-2024";
            terminatedContract.ContractState = ContractState.Terminate;

            var activeContract = TestDataBuilder.Contract(
                populatedUnit.Id, tenant2.Id, dep3.Id, today.AddMonths(-2), today.AddMonths(10).AddDays(-1), 72_000m);
            activeContract.InvoiceNo = "INV-ACTIVE";
            activeContract.ContractState = ContractState.New;

            db.AddRange(upcomingContract, expiredContract, terminatedContract, activeContract);
            await db.SaveChangesAsync();

            cOldId = expiredContract.Id;
            cTermId = terminatedContract.Id;
            cActiveId = activeContract.Id;
            cUpcomingId = upcomingContract.Id;
        });

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);

        var html = await client.GetStringAsync($"/Unit/Get/{populatedUnitId}");
        Assert.Contains("Contract History", html);
        Assert.Contains("4 Contracts", html);
        Assert.Contains("Oldest First", html);

        // Chronological order: Expired (2023) < Terminated (2024) < Active (today-2m) < Upcoming (today+2m)
        var oldIdx = html.IndexOf("INV-OLD-2023", StringComparison.Ordinal);
        var termIdx = html.IndexOf("INV-TERM-2024", StringComparison.Ordinal);
        var activeIdx = html.IndexOf("INV-ACTIVE", StringComparison.Ordinal);
        var upcomingIdx = html.IndexOf("INV-UPCOMING", StringComparison.Ordinal);
        Assert.True(oldIdx > 0 && oldIdx < termIdx && termIdx < activeIdx && activeIdx < upcomingIdx);

        Assert.Contains("Tariq Zayed", html);
        Assert.Contains("Huda Nasser", html);
        Assert.Contains("12 Months", html);
        Assert.Contains("AED 50,000.00", html);
        Assert.Contains("AED 72,000.00", html);
        Assert.Contains($"/Contract/Get/{cOldId}", html);
        Assert.Contains($"/Payment/GetContract/{cActiveId}", html);
        Assert.Contains($"/Tenant/Get/{tenant1Id}", html);
        Assert.Contains($"/Tenant/Get/{tenant2Id}", html);
        Assert.Contains($"/Contract/Create?unitId={populatedUnitId}", html);
        Assert.Contains("unit-contract-history.js", html);

        // Unit without contracts renders empty state cleanly
        var emptyHtml = await client.GetStringAsync($"/Unit/Get/{emptyUnitId}");
        Assert.Contains("0 Contracts", emptyHtml);
        Assert.Contains("No contract records found for this unit yet.", emptyHtml);
        Assert.Contains($"/Contract/Create?unitId={emptyUnitId}", emptyHtml);

        // + New Contract pre-selects the vacant unit and its property
        var createPrefillResponse = await client.GetAsync($"/Contract/Create?unitId={emptyUnitId}");
        Assert.Equal(HttpStatusCode.OK, createPrefillResponse.StatusCode);
        var createPrefillHtml = await createPrefillResponse.Content.ReadAsStringAsync();
        Assert.Contains($"data-selected=\"{projectId}\"", createPrefillHtml);
        Assert.Contains($"<option selected=\"selected\" value=\"{emptyUnitId}\">PR-102</option>", createPrefillHtml);
    }

    [Fact]
    public async Task UnitWithEndedContract_TransitionsAutomaticallyToVacantAndShowsExpiredInHistory()
    {
        using var factory = new CustomWebApplicationFactory();
        int endedUnitId = 0;
        int activeUnitId = 0;
        int projectId = 0;

        await factory.WithDbContextAsync(async db =>
        {
            await TestDataBuilder.SeedAuditUserAsync(db);
            var project = TestDataBuilder.Project("Expiry Sync Tower");
            var tenant = TestDataBuilder.Tenant("expiry-sync");
            var dep1 = TestDataBuilder.Deposit();
            var dep2 = TestDataBuilder.Deposit();
            db.AddRange(project, tenant, dep1, dep2);
            await db.SaveChangesAsync();
            projectId = project.Id;

            var endedUnit = TestDataBuilder.Unit(project.Id, "ES-101", UnitState.Occupied);
            var activeUnit = TestDataBuilder.Unit(project.Id, "ES-102", UnitState.Occupied);
            db.AddRange(endedUnit, activeUnit);
            await db.SaveChangesAsync();
            endedUnitId = endedUnit.Id;
            activeUnitId = activeUnit.Id;

            var endedContract = TestDataBuilder.Contract(
                endedUnit.Id,
                tenant.Id,
                dep1.Id,
                DateTime.Today.AddMonths(-2),
                DateTime.Today.AddDays(-5),
                12_000m);
            endedContract.InvoiceNo = "INV-ENDED-101";
            endedContract.ContractState = ContractState.New;

            var activeContract = TestDataBuilder.Contract(
                activeUnit.Id,
                tenant.Id,
                dep2.Id,
                DateTime.Today.AddMonths(-1),
                DateTime.Today.AddMonths(11),
                24_000m);
            activeContract.InvoiceNo = "INV-ACTIVE-102";
            activeContract.ContractState = ContractState.New;

            db.AddRange(endedContract, activeContract);
            await db.SaveChangesAsync();
        });

        using var client = factory.CreateAuthenticatedClient(TestDataBuilder.AuditUserId, ApplicationRoles.Employee);

        var endedUnitHtml = await client.GetStringAsync($"/Unit/Get/{endedUnitId}");
        Assert.Contains("Vacant", endedUnitHtml);
        Assert.Contains("INV-ENDED-101", endedUnitHtml);
        Assert.Contains("data-status=\"Expired\"", endedUnitHtml);
        Assert.DoesNotContain("Occupied", endedUnitHtml);

        var activeUnitHtml = await client.GetStringAsync($"/Unit/Get/{activeUnitId}");
        Assert.Contains("Occupied", activeUnitHtml);
        Assert.Contains("INV-ACTIVE-102", activeUnitHtml);
        Assert.Contains("data-status=\"Active\"", activeUnitHtml);

        await factory.WithDbContextAsync(async db =>
        {
            var endedUnitDb = await db.Units.AsNoTracking().SingleAsync(u => u.Id == endedUnitId);
            var activeUnitDb = await db.Units.AsNoTracking().SingleAsync(u => u.Id == activeUnitId);
            Assert.Equal(UnitState.Vacant, endedUnitDb.State);
            Assert.Equal(UnitState.Occupied, activeUnitDb.State);

            var vacantHistory = await db.UnitHistories
                .AsNoTracking()
                .Where(h => h.UnitId == endedUnitId && h.State == UnitState.Vacant)
                .ToListAsync();
            Assert.Single(vacantHistory);
        });

        var createResponse = await client.GetAsync($"/Contract/Create?unitId={endedUnitId}");
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
        var createHtml = await createResponse.Content.ReadAsStringAsync();
        Assert.Contains($"data-selected=\"{projectId}\"", createHtml);
        Assert.Contains($"<option selected=\"selected\" value=\"{endedUnitId}\">ES-101</option>", createHtml);
    }
}
