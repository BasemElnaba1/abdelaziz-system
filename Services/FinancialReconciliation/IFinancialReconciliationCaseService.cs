using HossamFullAuth.ViewModels.FinancialReconciliation;

namespace HossamFullAuth.Services.FinancialReconciliation;

public interface IFinancialReconciliationCaseService
{
    Task<FinancialReconciliationCaseOperationResult> CreateAsync(int paymentId, CancellationToken cancellationToken = default);
    Task<FinancialReconciliationCaseDetailsViewModel?> GetDetailsAsync(int caseId, string? userName, CancellationToken cancellationToken = default);
    Task<FinancialReconciliationCaseOperationResult> UpdateDecisionAsync(FinancialReconciliationDecisionForm form, CancellationToken cancellationToken = default);
    Task<FinancialReconciliationCaseOperationResult> AddEvidenceAsync(FinancialReconciliationEvidenceUploadForm form, CancellationToken cancellationToken = default);
    Task<FinancialReconciliationCaseOperationResult> SubmitAsync(FinancialReconciliationTransitionForm form, CancellationToken cancellationToken = default);
    Task<FinancialReconciliationCaseOperationResult> ApproveAsync(FinancialReconciliationTransitionForm form, CancellationToken cancellationToken = default);
    Task<FinancialReconciliationCaseOperationResult> RejectAsync(FinancialReconciliationRejectionForm form, CancellationToken cancellationToken = default);
    Task<FinancialReconciliationCaseOperationResult> CancelAsync(FinancialReconciliationTransitionForm form, CancellationToken cancellationToken = default);
    Task<FinancialReconciliationEvidenceDownload?> GetEvidenceAsync(int caseId, int evidenceId, CancellationToken cancellationToken = default);
}
