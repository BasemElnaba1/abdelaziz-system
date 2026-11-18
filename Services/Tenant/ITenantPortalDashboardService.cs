using HossamFullAuth.ViewModels.TenantPortal;

namespace HossamFullAuth.Services.Tenant;

public interface ITenantPortalDashboardService
{
    Task<TenantPortalDashboardViewModel?> GetDashboardAsync(
        int? contractId = null,
        CancellationToken cancellationToken = default, string? list = null);
}
