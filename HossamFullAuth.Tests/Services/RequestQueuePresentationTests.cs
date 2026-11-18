using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Pagination;
using HossamFullAuth.ViewModels.Request;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.Tests.Services;

public sealed class RequestQueuePresentationTests
{
    [Fact]
    public void EmployeeApprovalsComeFirst_AndTenantApprovalsRemainViewOnly()
    {
        var employee = Row(1, StateOfRequest.AwaitingApproval) with { Coverage = CoverageType.OwnerExtraCharge };
        var tenant = Row(2, StateOfRequest.AwaitingApproval) with { Coverage = CoverageType.TenantPaid, Priority = RequestPriority.Urgent };
        var completed = Row(3, StateOfRequest.completed);
        var result = RequestQueuePresentation.Build([tenant, completed, employee], Filters(""));
        Assert.Equal(1, result.Requests[0].Id);
        Assert.Equal(1, result.Counts["action"]);
        Assert.Equal(3, result.Counts["all"]);
        Assert.Equal("Approve Cost", RequestQueuePresentation.ActionLabel(employee));
        Assert.Equal("View", RequestQueuePresentation.ActionLabel(tenant));
        Assert.Equal("View", RequestQueuePresentation.ActionLabel(completed));
    }

    [Fact]
    public void CombinedFiltersAndTabs_KeepCountsAndExportRowsConsistent()
    {
        var review = Row(1, StateOfRequest.SupplierAssigned) with { Priority = RequestPriority.Urgent };
        var progress = Row(2, StateOfRequest.inprogress) with { Priority = RequestPriority.Urgent };
        var excluded = Row(3, StateOfRequest.SupplierAssigned) with { PropertyName = "Other building" };
        var result = RequestQueuePresentation.Build([review, progress, excluded],
            Filters("?property=Building&service=Plumbing&priority=Urgent&date=2026-09-16&tab=review"));
        Assert.Equal(1, Assert.Single(result.Requests).Id);
        Assert.Equal(2, result.Counts["all"]);
        Assert.Equal(1, result.Counts["progress"]);
        Assert.Equal(1, result.Counts["review"]);
    }

    [Fact]
    public void GoodsTotalsUseSavedQuantities_SeparateSuppliersAndCompletedJobs_AndRespectTabs()
    {
        var first = Row(1, StateOfRequest.completed) with { SupplierId = 1, SupplierName = "First", RequiredGoods = [new() { SupplierGoodId = 11, Name = "Tap", Quantity = 3 }] };
        var second = Row(2, StateOfRequest.inprogress) with { SupplierId = 1, SupplierName = "First", RequiredGoods = [new() { SupplierGoodId = 11, Name = "Tap", Quantity = 2 }, new() { SupplierGoodId = 12, Name = "Pipe", Quantity = 9 }] };
        var other = Row(3, StateOfRequest.completed) with { SupplierId = 2, SupplierName = "Second", RequiredGoods = [new() { SupplierGoodId = 21, Name = "Tap", Quantity = 7 }] };
        var all = RequestQueuePresentation.Build([first, second, other], Filters("?goods=tap"));
        Assert.Equal(2, all.GoodsUsage.Count);
        Assert.Equal(new GoodsUsageSummary("First", "Tap", 3, 2, 2), all.GoodsUsage[0]);
        Assert.Equal(new GoodsUsageSummary("Second", "Tap", 7, 0, 1), all.GoodsUsage[1]);
        var completed = RequestQueuePresentation.Build([first, second, other], Filters("?goods=tap&tab=completed"));
        Assert.Equal(new GoodsUsageSummary("First", "Tap", 3, 0, 1), completed.GoodsUsage[0]);
    }

    private static ListPagination Filters(string query)
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString(query);
        return new(new HttpContextAccessor { HttpContext = context });
    }

    private static StaffRequestQueueItem Row(int id, StateOfRequest status) =>
        new(id, $"Request-{id}", "Resident", "Resident", "Building", "Unit 1", "Plumbing", new DateTime(2026, 9, 16), status);
}
