using HossamFullAuth.Data;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using Microsoft.EntityFrameworkCore;
using TenantEntity = HossamFullAuth.Models.Entities.Tenant;

namespace HossamFullAuth.Services.Tenant;

public sealed class CurrentTenantService(
    AppDbContext context,
    ICurrentUser currentUser) : ICurrentTenantService
{
    public Task<TenantEntity?> GetCurrentTenantAsync(CancellationToken cancellationToken = default)
    {
        if (!IsNormalPortalUser() || string.IsNullOrWhiteSpace(currentUser.UserId))
        {
            return Task.FromResult<TenantEntity?>(null);
        }

        var applicationUserId = currentUser.UserId;
        return context.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(
                tenant => !tenant.IsDeleted && tenant.ApplicationUserId == applicationUserId,
                cancellationToken);
    }

    public async Task<bool> CanAccessTenantAsync(
        int tenantId,
        CancellationToken cancellationToken = default)
    {
        var tenant = await GetCurrentTenantAsync(cancellationToken);
        return tenant?.Id == tenantId;
    }

    private bool IsNormalPortalUser() =>
        currentUser.IsAuthenticated
        && currentUser.IsInRole(ApplicationRoles.User)
        && !currentUser.IsInRole(ApplicationRoles.Supplier)
        && !currentUser.IsInRole(ApplicationRoles.Admin)
        && !currentUser.IsInRole(ApplicationRoles.Employee)
        && !currentUser.IsInRole(ApplicationRoles.Owner);
}
