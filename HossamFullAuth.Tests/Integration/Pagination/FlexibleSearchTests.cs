using System.IO.Compression;
using HossamFullAuth.Models.Entities;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Pagination;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.Report;
using HossamFullAuth.Services.SupplierContract;
using HossamFullAuth.Tests.Builders;
using HossamFullAuth.Tests.Infrastructure;
using HossamFullAuth.ViewModels.Report;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.Tests.Integration.Pagination;

public sealed class FlexibleSearchTests
{
    [Fact]
    public async Task ContractFilters_CombineBeforePaging_AndIncludeEntireEndDate()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(db.Context);
        var project = TestDataBuilder.Project();
        var tenant = TestDataBuilder.Tenant("Target");
        var deposit = TestDataBuilder.Deposit();
        db.Context.AddRange(project, tenant, deposit);
        await db.Context.SaveChangesAsync();
        var unit = TestDataBuilder.Unit(project.Id, "A-101");
        db.Context.Add(unit);
        await db.Context.SaveChangesAsync();
        var end = new DateTime(2026, 9, 30, 23, 59, 0);
        db.Context.AddRange(
            TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id, end.AddYears(-1), end, 12000),
            TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id, end.AddYears(-1), end, 24000),
            TestDataBuilder.Contract(unit.Id, tenant.Id, deposit.Id, end.AddYears(-1), end.AddDays(1), 12000));
        await db.Context.SaveChangesAsync();
        var paging = Paging("?tenant=TARGET&unit=101&endFrom=2026-09-30&endTo=2026-09-30&min=12000&max=12000");
        var result = await new CatalogIndexQuery(db.Context, paging).ContractsAsync(default);
        Assert.Single(result.Contracts);
        Assert.Equal(1, paging.Model!.TotalRecords);
        Assert.Equal(12000, result.Contracts[0].ContractAmount);
    }

    [Fact]
    public async Task SupplierContracts_SearchReferenceAndService_WithCombinedFilters()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(db.Context);
        var project = TestDataBuilder.Project("Marina");
        var supplier = TestDataBuilder.Supplier();
        var service = TestDataBuilder.ServiceType();
        db.Context.AddRange(project, supplier, service);
        await db.Context.SaveChangesAsync();
        var contract = TestDataBuilder.Audit(new SupplierContract
        {
            SupplierId = supplier.Id, ProjectId = project.Id, Amount = 500,
            StartDate = new DateTime(2026, 1, 1), EndDate = new DateTime(2026, 9, 30, 23, 0, 0),
            CopyAtt = "", Services = [new SupplierContractService { TypeOfServiceId = service.Id }]
        });
        db.Context.Add(contract);
        await db.Context.SaveChangesAsync();
        var paging = Paging($"?q=SC-{contract.Id}&service=maint&location=MARINA&status=active&scope=property&endTo=2026-09-30&min=500&max=500");
        var query = new SupplierContractQueryService(db.Context, paging);
        var result = await query.GetIndexAsync(supplier.Id);
        Assert.Equal(contract.Id, Assert.Single(result.Contracts).Id);
        var serviceSearch = new SupplierContractQueryService(db.Context, Paging("?q=maintenance"));
        Assert.Single((await serviceSearch.GetIndexAsync(null)).Contracts);
        var excluded = new SupplierContractQueryService(db.Context, Paging("?status=closed"));
        Assert.Empty((await excluded.GetIndexAsync(null)).Contracts);
    }

    [Fact]
    public async Task ReportUnitFilters_KeepTotalsAndExportsInTheSameScope()
    {
        await using var db = await SqliteTestDatabase.CreateAsync();
        await TestDataBuilder.SeedAuditUserAsync(db.Context);
        var project = TestDataBuilder.Project();
        db.Context.Add(project);
        await db.Context.SaveChangesAsync();
        var match = TestDataBuilder.Unit(project.Id, "MATCH-101");
        match.FloorNo = "Penthouse";
        db.Context.AddRange(match, TestDataBuilder.Unit(project.Id, "EXCLUDED-202"));
        await db.Context.SaveChangesAsync();
        var filters = new MainReportFilterViewModel
        {
            ProjectId = project.Id, Search = "PENTHOUSE", UnitType = TypeOfUnit.Flat, UnitStatus = UnitState.Vacant,
            FromDate = new DateTime(2026, 1, 1), ToDate = new DateTime(2026, 1, 31)
        };
        var service = new MainReportService(db.UnitOfWork, new PaymentFinancialCollectionEvaluator(db.Context), db.Context, Paging("?pageSize=20"));
        var report = await service.BuildPageAsync(filters, true);
        Assert.Equal(match.Id, Assert.Single(report.Rows).UnitId);
        Assert.Equal(31, report.Totals.VacantDays);
        Assert.Equal(filters.Search, report.Filters.Search);
        var export = await service.ExportExcelAsync(filters);
        using var archive = new ZipArchive(new MemoryStream(export.Content));
        var xml = string.Join("\n", archive.Entries.Where(e => e.FullName.EndsWith(".xml")).Select(e =>
        {
            using var reader = new StreamReader(e.Open());
            return reader.ReadToEnd();
        }));
        Assert.Contains("MATCH-101", xml);
        Assert.DoesNotContain("EXCLUDED-202", xml);
        filters.Search = "missing";
        Assert.Empty((await service.BuildPageAsync(filters, true)).Rows);
    }

    private static ListPagination Paging(string query) => new(new HttpContextAccessor
    {
        HttpContext = new DefaultHttpContext { Request = { QueryString = new QueryString(query) } }
    });
}
