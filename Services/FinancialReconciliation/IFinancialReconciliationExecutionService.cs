using HossamFullAuth.ViewModels.FinancialReconciliation;

namespace HossamFullAuth.Services.FinancialReconciliation;

public interface IFinancialReconciliationExecutionService
{
    Task<FinancialReconciliationExecutionPreviewViewModel?> GetPreviewAsync(
        int caseId,
        string? userName,
        CancellationToken cancellationToken = default);

    Task<FinancialReconciliationExecutionOperationResult> ExecuteAsync(
        FinancialReconciliationExecutionForm form,
        CancellationToken cancellationToken = default);

    Task<FinancialReconciliationHistoryViewModel> GetHistoryAsync(
        string? userName,
        CancellationToken cancellationToken = default);
}
