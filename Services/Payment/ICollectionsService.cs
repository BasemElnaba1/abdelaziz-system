using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Payment;

namespace HossamFullAuth.Services.Payment;

public interface ICollectionsService
{
    Task<CollectionsIndexViewModel> GetInstallmentsIndexAsync(
        int? projectId = null,
        ScheduledInstallmentStatus? status = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScheduledInstallmentSummaryViewModel>> GetContractInstallmentsAsync(
        int contractId,
        CancellationToken cancellationToken = default);

    Task<InstallmentDetailsViewModel?> GetInstallmentDetailsAsync(
        int installmentId,
        CancellationToken cancellationToken = default);

    Task<CollectionsOperationResult> RecordTransactionAsync(
        RecordInstallmentTransactionInput input,
        CancellationToken cancellationToken = default);

    Task<CollectionsOperationResult> ClearChequeTransactionAsync(
        int transactionId,
        int propertyBankAccountId,
        DateTime clearedDate,
        CancellationToken cancellationToken = default);

    Task<CollectionsOperationResult> ReplaceChequeTransactionAsync(
        ReplaceChequeTransactionInput input,
        CancellationToken cancellationToken = default);
}
