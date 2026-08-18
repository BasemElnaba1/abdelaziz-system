namespace HossamFullAuth.ViewModels.Payment;

public sealed record PaymentIndexViewModel(
    IReadOnlyList<CustomizeViewPaymentViewModel> Payments,
    IReadOnlyList<PaymentPropertyFilterViewModel> Properties,
    PaymentSummaryViewModel Summary);

public sealed record PaymentPropertyFilterViewModel(int ProjectId, string ProjectName);

public sealed record PaymentSummaryViewModel(
    decimal CollectedThisMonth,
    decimal Outstanding,
    int Received,
    int Overdue,
    int Bounced);
