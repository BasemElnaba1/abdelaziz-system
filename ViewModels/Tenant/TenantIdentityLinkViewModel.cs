using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.ViewModels.Tenant;

public sealed class TenantIdentityLinkViewModel
{
    public int TenantId { get; init; }
    public string TenantName { get; init; } = string.Empty;
    public string? LinkedApplicationUserId { get; init; }
    public string? LinkedAccountEmail { get; init; }

    [Required(ErrorMessage = "Select an existing normal-user account.")]
    [Display(Name = "Identity account")]
    public string ApplicationUserId { get; set; } = string.Empty;

    public IReadOnlyList<TenantIdentityCandidateViewModel> Candidates { get; init; } = [];
}

public sealed record TenantIdentityCandidateViewModel(
    string ApplicationUserId,
    string DisplayName,
    string Email);

public sealed record PendingTenantAccountViewModel(
    string ApplicationUserId,
    string DisplayName,
    string Email,
    DateTime RequestedAt,
    int? MatchedTenantId,
    string? MatchedTenantName);

public sealed record PendingTenantAccountNotificationsViewModel(
    int TotalCount,
    IReadOnlyList<PendingTenantAccountViewModel> Items)
{
    public static PendingTenantAccountNotificationsViewModel Empty { get; } = new(0, []);
}

public enum TenantPortalAccessStatus
{
    Pending,
    Approved,
    Rejected
}

public sealed record TenantPortalAccessTenantOptionViewModel(
    int TenantId,
    string DisplayName,
    string Email);

public sealed record TenantPortalAccessAccountViewModel(
    string ApplicationUserId,
    string DisplayName,
    string Email,
    DateTime RequestedAt,
    TenantPortalAccessStatus Status,
    int? TenantId,
    string? TenantName,
    IReadOnlyList<TenantPortalAccessTenantOptionViewModel> TenantOptions);

public sealed record TenantPortalAccessContractViewModel(
    int ContractId,
    string ContractNumber,
    string ProjectName,
    string UnitName,
    DateTime StartDate,
    DateTime EndDate,
    string Status);

public sealed record TenantPortalAccessReviewViewModel(
    TenantPortalAccessAccountViewModel Account,
    int? SelectedTenantId,
    string? SelectedTenantName,
    string? SelectedTenantEmail,
    IReadOnlyList<TenantPortalAccessContractViewModel> Contracts)
{
    public bool HasRelevantContract => Contracts.Count > 0;
}

public sealed record TenantPortalAccessIndexViewModel(
    IReadOnlyList<TenantPortalAccessAccountViewModel> Accounts)
{
    public int? TotalPending { get; init; }
    public int PendingCount => TotalPending ?? Accounts.Count(item => item.Status == TenantPortalAccessStatus.Pending);
    public int? TotalApproved { get; init; }
    public int ApprovedCount => TotalApproved ?? Accounts.Count(item => item.Status == TenantPortalAccessStatus.Approved);
    public int? TotalRejected { get; init; }
    public int RejectedCount => TotalRejected ?? Accounts.Count(item => item.Status == TenantPortalAccessStatus.Rejected);
}
