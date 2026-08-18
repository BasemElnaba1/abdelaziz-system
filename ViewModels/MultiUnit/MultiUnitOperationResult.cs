namespace HossamFullAuth.ViewModels.MultiUnit;

public sealed class MultiUnitOperationResult
{
    public bool Succeeded { get; init; }
    public int? ContractId { get; init; }
    public IReadOnlyList<MultiUnitOperationError> Errors { get; init; } = [];

    public static MultiUnitOperationResult Success(int contractId) => new()
    {
        Succeeded = true,
        ContractId = contractId
    };

    public static MultiUnitOperationResult Failure(string field, string message) => new()
    {
        Errors = [new MultiUnitOperationError(field, message)]
    };
}

public sealed record MultiUnitOperationError(string Field, string Message);
