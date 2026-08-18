namespace HossamFullAuth.ViewModels.Account;

public sealed record BankAccountIndexViewModel(
    int OwnerId,
    string OwnerName,
    IReadOnlyList<ViewAccountViewModel> Accounts);
