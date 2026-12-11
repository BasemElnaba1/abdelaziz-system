namespace HossamFullAuth.ViewModels.Payment;

public sealed record PaymentIndexViewModel(
    IReadOnlyList<CustomizeViewPaymentViewModel> Payments,
    IReadOnlyList<PaymentPropertyFilterViewModel> Properties,
    PaymentSummaryViewModel Summary)
{
    public string Stage { get; init; } = "all";
    public HossamFullAuth.ViewModels.Cheque.ChequeIndexViewModel? Cheques { get; init; }
    public IReadOnlyList<HossamFullAuth.ViewModels.Cheque.ChequeBankBatchListItemViewModel> BankBatches { get; init; } = [];
}

public sealed record PaymentPropertyFilterViewModel(int ProjectId, string ProjectName);

public sealed record PaymentSummaryViewModel(
    decimal CollectedThisMonth,
    decimal Outstanding,
    int AwaitingChequeClearance,
    int Overdue,
    int Returned,
    int RequiresReview,
    decimal CashOnHand = 0m,
    string? SelectedPropertyName = null,
    int LegalActionContractsCount = 0,
    decimal LegalFrozenTotalAmount = 0m);
