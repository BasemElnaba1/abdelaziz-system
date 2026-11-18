using HossamFullAuth.ViewModels.FinancialReconciliation;

namespace HossamFullAuth.Services.FinancialReconciliation;

public interface IFinancialReconciliationIntegrityService
{
    Task<FinancialReconciliationIntegrityIndexViewModel?> GetIndexAsync(
        FinancialReconciliationIntegrityFilter filter,
        string? userName,
        CancellationToken cancellationToken = default);

    Task<FinancialReconciliationIntegrityDetailsViewModel?> GetDetailsAsync(
        int executionId,
        string? userName,
        CancellationToken cancellationToken = default);
}
