using HossamFullAuth.Data;
using HossamFullAuth.Models.Enums;
using Microsoft.EntityFrameworkCore;
namespace HossamFullAuth.Services.Request;
public interface IMaintenanceRoutingService
{
    Task RouteAsync(Models.Entities.Request request, CancellationToken ct = default);
}
public sealed class MaintenanceRoutingService(AppDbContext db) : IMaintenanceRoutingService
{
    public async Task RouteAsync(Models.Entities.Request request, CancellationToken ct = default)
    {
        if (request.Id != 0) throw new InvalidOperationException("Automatic routing applies only to new requests.");
        var suppliers = SupplierRequestEligibility.ForRequest(db, request.TypeOfServiceId, request.ProjectId, request.UnitId, DateTime.Today);
        var contract = await SupplierRequestEligibility.ContractsForRequest(db, request.TypeOfServiceId, request.ProjectId, request.UnitId, DateTime.Today)
            .Where(c => suppliers.Any(s => s.Id == c.SupplierId)
                && (c.Services.Any(x => x.TypeOfServiceId == request.TypeOfServiceId) || c.TypeOfServiceId == request.TypeOfServiceId))
            .OrderByDescending(c => c.UnitId.HasValue).ThenByDescending(c => c.StartDate).ThenBy(c => c.Id).FirstOrDefaultAsync(ct);
        request.SupplierId = contract?.SupplierId;
        request.SupplierAssignedAt = contract == null ? null : DateTime.UtcNow;
        request.AssignedSupplierContractId = contract?.Id;
        request.CoverageType = contract?.CoverageType ?? CoverageType.OwnerExtraCharge;
        request.State = contract == null ? StateOfRequest.Unassigned : StateOfRequest.SupplierAssigned;
    }
}
