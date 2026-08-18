namespace HossamFullAuth.ViewModels.Cheque;

public sealed record ChequeIndexViewModel(
    IReadOnlyList<ViewChequeViewModel> Cheques,
    int TotalCount,
    int ValidCount,
    decimal TotalAmount);
