using HossamFullAuth.ViewModels.Tenant;

namespace HossamFullAuth.Services.Tenant;

public interface ITenantIdentityLinkService
{
    Task<TenantPortalAccessIndexViewModel> GetPortalAccessAccountsAsync(
        CancellationToken cancellationToken = default);

    Task<TenantPortalAccessAccountViewModel?> GetPortalAccessAccountAsync(
        string applicationUserId,
        CancellationToken cancellationToken = default);

    Task<TenantPortalAccessReviewViewModel?> GetPortalAccessReviewAsync(
        string applicationUserId,
        int? tenantId,
        CancellationToken cancellationToken = default);

    Task<TenantOperationResult> ApprovePortalAccessAsync(
        string applicationUserId,
        int tenantId,
        CancellationToken cancellationToken = default);

    Task<TenantOperationResult> RejectPortalAccessAsync(
        string applicationUserId,
        CancellationToken cancellationToken = default);

    Task<bool> IsPortalAccessApprovedAsync(
        string applicationUserId,
        CancellationToken cancellationToken = default);

    Task<PendingTenantAccountNotificationsViewModel> GetPendingAccountNotificationsAsync(
        int maximumItems = 5,
        CancellationToken cancellationToken = default);

    Task<TenantIdentityLinkViewModel?> GetLinkModelAsync(
        int tenantId,
        CancellationToken cancellationToken = default);

    Task<TenantOperationResult> LinkAsync(
        int tenantId,
        string applicationUserId,
        CancellationToken cancellationToken = default);
}
