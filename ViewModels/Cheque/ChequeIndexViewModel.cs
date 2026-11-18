namespace HossamFullAuth.ViewModels.Cheque;

using HossamFullAuth.Models.Enums;

public sealed record ChequeIndexViewModel(
    IReadOnlyList<ViewChequeViewModel> Cheques,
    int TotalCount,
    int ValidCount,
    decimal TotalAmount,
    IReadOnlyList<ChequeStatusSummaryViewModel> StatusSummaries,
    IReadOnlyList<ViewChequeViewModel> EligibleCheques)
{
    public ChequeStatusSummaryViewModel Summary(ChequeStatus status) =>
        StatusSummaries.First(item => item.Status == status);
}

public sealed record ChequeStatusSummaryViewModel(
    ChequeStatus Status,
    int Count,
    decimal TotalAmount);

public sealed record ChequeRelatedRecordViewModel(
    int? PaymentId,
    int ContractId,
    string ContractReference,
    int TenantId,
    string TenantName,
    string ProjectName,
    string UnitName,
    DateTime? DueDate);
