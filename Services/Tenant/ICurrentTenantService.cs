using TenantEntity = HossamFullAuth.Models.Entities.Tenant;

namespace HossamFullAuth.Services.Tenant;

public interface ICurrentTenantService
{
    const string UnlinkedAccountMessage =
        "Your account is not linked to a tenant profile. Please contact management.";

    Task<TenantEntity?> GetCurrentTenantAsync(CancellationToken cancellationToken = default);
    Task<bool> CanAccessTenantAsync(int tenantId, CancellationToken cancellationToken = default);
}
