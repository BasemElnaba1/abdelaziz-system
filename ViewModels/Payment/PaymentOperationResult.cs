namespace HossamFullAuth.ViewModels.Payment;

public sealed class PaymentOperationResult
{
    public bool Succeeded { get; init; }
    public int? ContractId { get; init; }
    public IReadOnlyList<PaymentOperationError> Errors { get; init; } = [];

    public static PaymentOperationResult Success(int contractId) => new()
    {
        Succeeded = true,
        ContractId = contractId
    };

    public static PaymentOperationResult Failure(string field, string message) => new()
    {
        Errors = [new PaymentOperationError(field, message)]
    };
}

public sealed record PaymentOperationError(string Field, string Message);
