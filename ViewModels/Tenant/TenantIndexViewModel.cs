namespace HossamFullAuth.ViewModels.Tenant;

public sealed record TenantIndexViewModel(
    IReadOnlyList<ViewTenantViewModel> Tenants,
    TenantSummaryViewModel Summary);

public sealed record TenantSummaryViewModel(
    int Total,
    int Active,
    int Individuals,
    int Companies);
