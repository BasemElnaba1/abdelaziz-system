namespace HossamFullAuth.ViewModels.Unit;

public sealed record UnitProjectDetailsOptions(
    IReadOnlyList<ViewModels.Owner.ViewOwnerViewModel> Owners,
    IReadOnlyList<ViewModels.Project.ViewProjectViewModel> Projects,
    IReadOnlyList<ViewModels.Account.ViewAccountViewModel> BankAccounts);

public sealed class UnitOperationResult
{
    public bool Succeeded { get; init; }
    public IReadOnlyList<UnitOperationError> Errors { get; init; } = [];

    public static UnitOperationResult Success() => new() { Succeeded = true };

    public static UnitOperationResult Failure(string field, string message) => new()
    {
        Errors = [new UnitOperationError(field, message)]
    };
}

public sealed record UnitOperationError(string Field, string Message);
