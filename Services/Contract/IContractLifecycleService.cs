using HossamFullAuth.ViewModels.Contract;

namespace HossamFullAuth.Services.Contract;

public interface IContractLifecycleService
{
    Task<EscalateToLegalPreviewViewModel?> GetEscalateToLegalPreviewAsync(
        int contractId,
        CancellationToken cancellationToken = default);

    Task<ContractLifecycleResult> EscalateToLegalAsync(
        EscalateToLegalInput input,
        CancellationToken cancellationToken = default);

    Task<ContractLifecycleResult> SettleLegalCaseAsync(
        SettleLegalCaseInput input,
        CancellationToken cancellationToken = default);

    Task<ContractLifecycleResult> MarkLegalCaseBadDebtAsync(
        MarkLegalCaseBadDebtInput input,
        CancellationToken cancellationToken = default);

    Task<EarlyTerminationPreviewViewModel?> PreviewEarlyTerminationAsync(
        int contractId,
        DateTime actualTerminationDate,
        CancellationToken cancellationToken = default);

    Task<ContractLifecycleResult> TerminateEarlyAsync(
        EarlyTerminationInput input,
        CancellationToken cancellationToken = default);

    Task<LegalCasesReportViewModel> GetLegalCasesReportAsync(
        string? statusFilter = "all",
        string? search = null,
        int? openCaseId = null,
        CancellationToken cancellationToken = default);

    Task<LegalCaseDetailDrawerViewModel?> GetLegalCaseDetailsAsync(
        int legalCaseId,
        CancellationToken cancellationToken = default);
}
