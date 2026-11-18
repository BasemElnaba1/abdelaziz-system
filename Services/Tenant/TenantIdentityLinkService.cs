using System.Data;
using HossamFullAuth.Data;
using HossamFullAuth.Models;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Security;
using HossamFullAuth.Services.Core;
using HossamFullAuth.ViewModels.Tenant;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.Services.Tenant;

public sealed class TenantIdentityLinkService(
    AppDbContext context,
    UserManager<Users> userManager,
    ICurrentUser currentUser,
    ILogger<TenantIdentityLinkService> logger,
    HossamFullAuth.Services.Pagination.ListPagination? pagination = null) : ITenantIdentityLinkService
{
    public async Task<TenantPortalAccessIndexViewModel> GetPortalAccessAccountsAsync(
        CancellationToken cancellationToken = default)
    {
        if (!IsStaffUser())
        {
            return new TenantPortalAccessIndexViewModel([]);
        }

        var excluded = new[] { ApplicationRoles.Admin, ApplicationRoles.Employee, ApplicationRoles.Owner, ApplicationRoles.Supplier };
        var query = context.Users.AsNoTracking().Where(u => !u.IsSupplierAccount
            && !context.UserRoles.Any(ur => ur.UserId == u.Id && context.Roles.Any(r => r.Id == ur.RoleId && excluded.Contains(r.Name!))));
        var q = pagination?.Value("q").ToLower() ?? "";
        if (q != "") query = query.Where(u => (u.FullName + " " + u.Email).ToLower().Contains(q));
        var classified = query.Select(u => new { User = u,
            HasRole = context.UserRoles.Any(ur => ur.UserId == u.Id && context.Roles.Any(r => r.Id == ur.RoleId && r.Name == ApplicationRoles.User)),
            Linked = context.Tenants.Any(t => !t.IsDeleted && t.ApplicationUserId == u.Id) });
        var totals = await classified.GroupBy(_ => 1).Select(g => new {
            Pending = g.Count(u => u.HasRole && !u.Linked),
            Approved = g.Count(u => u.HasRole && u.Linked),
            Rejected = g.Count(u => !u.HasRole)
        }).SingleOrDefaultAsync(cancellationToken);
        if (pagination?.HasRequest == true)
        {
            var status = pagination.Value("status").ToLower();
            classified = status == "approved" ? classified.Where(u => u.HasRole && u.Linked)
                : status == "rejected" ? classified.Where(u => !u.HasRole)
                : classified.Where(u => u.HasRole && !u.Linked);
            query = classified.Select(u => u.User);
        }
        if (pagination != null) query = await pagination.ApplyAsync(query.OrderByDescending(u => u.PortalAccessRequestedAt).ThenBy(u => u.Id), cancellationToken);
        var users = await query.OrderByDescending(u => u.PortalAccessRequestedAt).ThenBy(u => u.Id).Select(u => new
        {
            u.Id, u.FullName, u.Email, u.UserName, u.PortalAccessRequestedAt,
            HasRole = context.UserRoles.Any(ur => ur.UserId == u.Id && context.Roles.Any(r => r.Id == ur.RoleId && r.Name == ApplicationRoles.User))
        }).ToListAsync(cancellationToken);
        var ids = users.Select(u => u.Id).ToArray();
        var tenants = await context.Tenants.AsNoTracking().Where(t => !t.IsDeleted && (t.ApplicationUserId == null || ids.Contains(t.ApplicationUserId)))
            .Select(t => new { t.Id, t.ApplicationUserId, t.Email, Name = t.FirstName + " " + t.LastName }).ToListAsync(cancellationToken);
        var accounts = users.Select(u =>
        {
            var tenant = tenants.SingleOrDefault(t => t.ApplicationUserId == u.Id);
            var email = u.Email ?? u.UserName ?? "";
            var options = tenants.Where(t => t.ApplicationUserId == null || t.ApplicationUserId == u.Id).OrderByDescending(t => t.Email == email).ThenBy(t => t.Name)
                .Select(t => new TenantPortalAccessTenantOptionViewModel(t.Id, t.Name.Trim(), t.Email)).ToList();
            return new TenantPortalAccessAccountViewModel(u.Id, string.IsNullOrWhiteSpace(u.FullName) ? email : u.FullName,
                email, u.PortalAccessRequestedAt, tenant != null && u.HasRole ? TenantPortalAccessStatus.Approved : u.HasRole ? TenantPortalAccessStatus.Pending : TenantPortalAccessStatus.Rejected,
                tenant?.Id, tenant?.Name.Trim(), options);
        }).ToList();
        return new TenantPortalAccessIndexViewModel(accounts) { TotalPending = totals?.Pending ?? 0, TotalApproved = totals?.Approved ?? 0, TotalRejected = totals?.Rejected ?? 0 };
    }

    public async Task<TenantPortalAccessAccountViewModel?> GetPortalAccessAccountAsync(
        string applicationUserId,
        CancellationToken cancellationToken = default)
    {
        if (!IsStaffUser() || string.IsNullOrWhiteSpace(applicationUserId))
        {
            return null;
        }

        var user = await userManager.FindByIdAsync(applicationUserId);
        return user == null ? null : await BuildPortalAccessAccountAsync(user, cancellationToken);
    }

    public async Task<TenantPortalAccessReviewViewModel?> GetPortalAccessReviewAsync(
        string applicationUserId,
        int? tenantId,
        CancellationToken cancellationToken = default)
    {
        var account = await GetPortalAccessAccountAsync(applicationUserId, cancellationToken);
        if (account == null)
        {
            return null;
        }

        var selectedTenantId = tenantId ?? account.TenantId;
        if (!selectedTenantId.HasValue)
        {
            var emailMatches = account.TenantOptions
                .Where(option => string.Equals(option.Email, account.Email, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (emailMatches.Count == 1)
            {
                selectedTenantId = emailMatches[0].TenantId;
            }
        }

        if (!selectedTenantId.HasValue)
        {
            return new TenantPortalAccessReviewViewModel(account, null, null, null, []);
        }

        if (!account.TenantOptions.Any(option => option.TenantId == selectedTenantId.Value))
        {
            return null;
        }

        var tenant = await context.Tenants.AsNoTracking()
            .Where(item => item.Id == selectedTenantId.Value && !item.IsDeleted)
            .Select(item => new
            {
                item.Id,
                Name = (item.FirstName + " " + item.LastName).Trim(),
                item.Email
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (tenant == null)
        {
            return null;
        }

        var contracts = await context.Contracts.AsNoTracking()
            .Where(contract => contract.TenantId == tenant.Id
                               && !contract.IsDeleted
                               && (contract.ContractState == ContractState.New
                                   || contract.ContractState == ContractState.ReNew))
            .OrderByDescending(contract => contract.EndDate)
            .Select(contract => new TenantPortalAccessContractViewModel(
                contract.Id,
                string.IsNullOrWhiteSpace(contract.TawtheeqNo)
                    ? $"Contract #{contract.Id}"
                    : contract.TawtheeqNo,
                contract.Unit.Project.Name,
                contract.Unit.Name,
                contract.StartDate,
                contract.EndDate,
                contract.ContractState.ToString()))
            .ToListAsync(cancellationToken);

        return new TenantPortalAccessReviewViewModel(
            account,
            tenant.Id,
            tenant.Name,
            tenant.Email,
            contracts);
    }

    public async Task<TenantOperationResult> ApprovePortalAccessAsync(
        string applicationUserId,
        int tenantId,
        CancellationToken cancellationToken = default)
    {
        if (!IsStaffUser())
        {
            return TenantOperationResult.Failure(string.Empty,
                "Only administrators and employees can approve tenant portal access.");
        }

        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        try
        {
            var user = await userManager.FindByIdAsync(applicationUserId);
            if (user == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TenantOperationResult.Failure(string.Empty, "The selected Identity user no longer exists.");
            }
            if (await HasPrivilegedRoleAsync(user))
            {
                await transaction.RollbackAsync(cancellationToken);
                return TenantOperationResult.Failure(string.Empty,
                    "The selected account must have only normal-user portal access.");
            }

            var tenant = await context.Tenants.SingleOrDefaultAsync(
                item => item.Id == tenantId && !item.IsDeleted,
                cancellationToken);
            if (tenant == null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TenantOperationResult.Failure(string.Empty, "Select an available tenant profile.");
            }

            var existingTenantId = await context.Tenants
                .Where(item => item.ApplicationUserId == user.Id)
                .Select(item => (int?)item.Id)
                .SingleOrDefaultAsync(cancellationToken);
            if (existingTenantId.HasValue && existingTenantId.Value != tenant.Id)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TenantOperationResult.Failure(string.Empty,
                    "This Identity user is already linked to another tenant.");
            }

            if (!string.IsNullOrWhiteSpace(tenant.ApplicationUserId)
                && !string.Equals(tenant.ApplicationUserId, user.Id, StringComparison.Ordinal))
            {
                await transaction.RollbackAsync(cancellationToken);
                return TenantOperationResult.Failure(string.Empty,
                    "This tenant is already linked to another Identity user.");
            }

            var hasRelevantContract = await context.Contracts.AsNoTracking().AnyAsync(
                contract => contract.TenantId == tenant.Id
                            && !contract.IsDeleted
                            && (contract.ContractState == ContractState.New
                                || contract.ContractState == ContractState.ReNew),
                cancellationToken);
            if (!hasRelevantContract)
            {
                await transaction.RollbackAsync(cancellationToken);
                return TenantOperationResult.Failure(string.Empty,
                    "The selected tenant has no active or renewed contract to verify.");
            }

            if (!await userManager.IsInRoleAsync(user, ApplicationRoles.User))
            {
                var addRole = await userManager.AddToRoleAsync(user, ApplicationRoles.User);
                if (!addRole.Succeeded)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return IdentityFailure(addRole, "Portal access could not be approved.");
                }
            }

            tenant.ApplicationUserId = user.Id;
            await context.SaveChangesAsync(cancellationToken);
            await userManager.UpdateSecurityStampAsync(user);
            await transaction.CommitAsync(cancellationToken);
            return TenantOperationResult.Success(tenant.Id);
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            logger.LogWarning(exception, "Approving tenant portal account {ApplicationUserId} failed.", applicationUserId);
            return TenantOperationResult.Failure(string.Empty,
                "Portal access changed in another request. Refresh and try again.");
        }
    }

    public async Task<TenantOperationResult> RejectPortalAccessAsync(
        string applicationUserId,
        CancellationToken cancellationToken = default)
    {
        if (!IsStaffUser())
        {
            return TenantOperationResult.Failure(string.Empty,
                "Only administrators and employees can reject tenant portal access.");
        }

        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        var user = await userManager.FindByIdAsync(applicationUserId);
        if (user == null || await HasPrivilegedRoleAsync(user))
        {
            await transaction.RollbackAsync(cancellationToken);
            return TenantOperationResult.Failure(string.Empty, "The portal account is not eligible for rejection.");
        }

        var linkedTenant = await context.Tenants.SingleOrDefaultAsync(
            item => item.ApplicationUserId == user.Id,
            cancellationToken);
        if (linkedTenant != null)
        {
            linkedTenant.ApplicationUserId = null;
        }

        if (await userManager.IsInRoleAsync(user, ApplicationRoles.User))
        {
            var removeRole = await userManager.RemoveFromRoleAsync(user, ApplicationRoles.User);
            if (!removeRole.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return IdentityFailure(removeRole, "Portal access could not be rejected.");
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        await userManager.UpdateSecurityStampAsync(user);
        await transaction.CommitAsync(cancellationToken);
        return TenantOperationResult.Success(linkedTenant?.Id ?? 0);
    }

    public async Task<bool> IsPortalAccessApprovedAsync(
        string applicationUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(applicationUserId))
        {
            return false;
        }

        var user = await userManager.FindByIdAsync(applicationUserId);
        return user != null
               && await IsNormalPortalUserAsync(user)
               && await context.Tenants.AsNoTracking().AnyAsync(
                   tenant => !tenant.IsDeleted && tenant.ApplicationUserId == applicationUserId,
                   cancellationToken);
    }

    public async Task<PendingTenantAccountNotificationsViewModel> GetPendingAccountNotificationsAsync(
        int maximumItems = 5,
        CancellationToken cancellationToken = default)
    {
        if (!IsStaffUser())
        {
            return PendingTenantAccountNotificationsViewModel.Empty;
        }

        maximumItems = Math.Clamp(maximumItems, 1, 20);
        var linkedUserIds = await context.Tenants
            .AsNoTracking()
            .Where(item => item.ApplicationUserId != null)
            .Select(item => item.ApplicationUserId!)
            .ToListAsync(cancellationToken);
        var linkedUserIdSet = linkedUserIds.ToHashSet(StringComparer.Ordinal);

        var availableTenants = await context.Tenants
            .AsNoTracking()
            .Where(item => !item.IsDeleted && item.ApplicationUserId == null)
            .Select(item => new
            {
                item.Id,
                item.Email,
                Name = item.FirstName + " " + item.LastName
            })
            .ToListAsync(cancellationToken);
        var tenantsByEmail = availableTenants
            .Where(item => !string.IsNullOrWhiteSpace(item.Email))
            .GroupBy(item => item.Email.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.OrdinalIgnoreCase);

        var normalUsers = await userManager.GetUsersInRoleAsync(ApplicationRoles.User);
        var pendingAccounts = new List<PendingTenantAccountViewModel>();
        foreach (var user in normalUsers.OrderByDescending(item => item.PortalAccessRequestedAt))
        {
            if (linkedUserIdSet.Contains(user.Id) || !await IsNormalPortalUserAsync(user))
            {
                continue;
            }

            var email = user.Email ?? user.UserName ?? string.Empty;
            var matchingTenants = tenantsByEmail.GetValueOrDefault(email.Trim());
            var matchedTenant = matchingTenants?.Count == 1 ? matchingTenants[0] : null;
            pendingAccounts.Add(new PendingTenantAccountViewModel(
                user.Id,
                string.IsNullOrWhiteSpace(user.FullName) ? email : user.FullName,
                email,
                user.PortalAccessRequestedAt,
                matchedTenant?.Id,
                matchedTenant?.Name.Trim()));
        }

        return new PendingTenantAccountNotificationsViewModel(
            pendingAccounts.Count,
            pendingAccounts.Take(maximumItems).ToList());
    }

    public async Task<TenantIdentityLinkViewModel?> GetLinkModelAsync(
        int tenantId,
        CancellationToken cancellationToken = default)
    {
        if (!IsStaffUser())
        {
            return null;
        }

        var tenant = await context.Tenants
            .AsNoTracking()
            .Where(item => item.Id == tenantId && !item.IsDeleted)
            .Select(item => new
            {
                item.Id,
                Name = item.FirstName + " " + item.LastName,
                item.ApplicationUserId,
                LinkedEmail = item.ApplicationUser == null ? null : item.ApplicationUser.Email
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (tenant == null)
        {
            return null;
        }

        var linkedUserIds = await context.Tenants
            .AsNoTracking()
            .Where(item => item.ApplicationUserId != null)
            .Select(item => item.ApplicationUserId!)
            .ToListAsync(cancellationToken);
        var normalUsers = await userManager.GetUsersInRoleAsync(ApplicationRoles.User);
        var candidates = new List<TenantIdentityCandidateViewModel>();
        foreach (var user in normalUsers.OrderBy(item => item.Email))
        {
            if (linkedUserIds.Contains(user.Id, StringComparer.Ordinal)
                && !string.Equals(user.Id, tenant.ApplicationUserId, StringComparison.Ordinal))
            {
                continue;
            }

            if (!await IsNormalPortalUserAsync(user))
            {
                continue;
            }

            candidates.Add(new TenantIdentityCandidateViewModel(
                user.Id,
                string.IsNullOrWhiteSpace(user.FullName) ? user.Email ?? user.UserName ?? user.Id : user.FullName,
                user.Email ?? user.UserName ?? string.Empty));
        }

        return new TenantIdentityLinkViewModel
        {
            TenantId = tenant.Id,
            TenantName = tenant.Name.Trim(),
            LinkedApplicationUserId = tenant.ApplicationUserId,
            LinkedAccountEmail = tenant.LinkedEmail,
            ApplicationUserId = tenant.ApplicationUserId ?? string.Empty,
            Candidates = candidates
        };
    }

    public async Task<TenantOperationResult> LinkAsync(
        int tenantId,
        string applicationUserId,
        CancellationToken cancellationToken = default)
    {
        return await ApprovePortalAccessAsync(applicationUserId, tenantId, cancellationToken);
    }

    private bool IsStaffUser() =>
        currentUser.IsAuthenticated
        && (currentUser.IsInRole(ApplicationRoles.Admin)
            || currentUser.IsInRole(ApplicationRoles.Employee));

    private async Task<TenantPortalAccessAccountViewModel?> BuildPortalAccessAccountAsync(
        Users user,
        CancellationToken cancellationToken)
    {
        var roles = await userManager.GetRolesAsync(user);
        if (user.IsSupplierAccount || roles.Contains(ApplicationRoles.Supplier, StringComparer.Ordinal)
            || roles.Contains(ApplicationRoles.Admin, StringComparer.Ordinal)
            || roles.Contains(ApplicationRoles.Employee, StringComparer.Ordinal)
            || roles.Contains(ApplicationRoles.Owner, StringComparer.Ordinal))
        {
            return null;
        }

        var linkedTenant = await context.Tenants.AsNoTracking()
            .Where(item => !item.IsDeleted && item.ApplicationUserId == user.Id)
            .Select(item => new { item.Id, Name = item.FirstName + " " + item.LastName })
            .SingleOrDefaultAsync(cancellationToken);
        var hasUserRole = roles.Contains(ApplicationRoles.User, StringComparer.Ordinal);
        var status = linkedTenant != null && hasUserRole
            ? TenantPortalAccessStatus.Approved
            : hasUserRole
                ? TenantPortalAccessStatus.Pending
                : TenantPortalAccessStatus.Rejected;
        var email = user.Email ?? user.UserName ?? string.Empty;
        var options = await context.Tenants.AsNoTracking()
            .Where(item => !item.IsDeleted
                           && (item.ApplicationUserId == null || item.ApplicationUserId == user.Id))
            .OrderByDescending(item => item.Email == email)
            .ThenBy(item => item.FirstName)
            .ThenBy(item => item.LastName)
            .Select(item => new TenantPortalAccessTenantOptionViewModel(
                item.Id,
                (item.FirstName + " " + item.LastName).Trim(),
                item.Email))
            .ToListAsync(cancellationToken);

        return new TenantPortalAccessAccountViewModel(
            user.Id,
            string.IsNullOrWhiteSpace(user.FullName) ? email : user.FullName,
            email,
            user.PortalAccessRequestedAt,
            status,
            linkedTenant?.Id,
            linkedTenant?.Name.Trim(),
            options);
    }

    private async Task<bool> HasPrivilegedRoleAsync(Users user)
    {
        var roles = await userManager.GetRolesAsync(user);
        return user.IsSupplierAccount || roles.Contains(ApplicationRoles.Supplier, StringComparer.Ordinal)
               || roles.Contains(ApplicationRoles.Admin, StringComparer.Ordinal)
               || roles.Contains(ApplicationRoles.Employee, StringComparer.Ordinal)
               || roles.Contains(ApplicationRoles.Owner, StringComparer.Ordinal);
    }

    private static TenantOperationResult IdentityFailure(IdentityResult result, string fallback) =>
        TenantOperationResult.Failure(
            result.Errors
                .Select(error => new TenantOperationError(string.Empty, error.Description))
                .DefaultIfEmpty(new TenantOperationError(string.Empty, fallback)));

    private async Task<bool> IsNormalPortalUserAsync(Users user)
    {
        var roles = await userManager.GetRolesAsync(user);
        return !user.IsSupplierAccount && !roles.Contains(ApplicationRoles.Supplier, StringComparer.Ordinal)
               && roles.Contains(ApplicationRoles.User, StringComparer.Ordinal)
               && !roles.Contains(ApplicationRoles.Admin, StringComparer.Ordinal)
               && !roles.Contains(ApplicationRoles.Employee, StringComparer.Ordinal)
               && !roles.Contains(ApplicationRoles.Owner, StringComparer.Ordinal);
    }
}
