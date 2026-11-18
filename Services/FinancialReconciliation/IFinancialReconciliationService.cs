using HossamFullAuth.ViewModels.FinancialReconciliation;

namespace HossamFullAuth.Services.FinancialReconciliation;

public interface IFinancialReconciliationService
{
    Task<FinancialReconciliationIndexViewModel> GetIndexAsync(
        FinancialReconciliationQuery query,
        string? userName,
        CancellationToken cancellationToken = default);

    Task<FinancialReconciliationDetailsViewModel?> GetDetailsAsync(
        int paymentId,
        string? userName,
        CancellationToken cancellationToken = default);
}
