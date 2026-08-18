namespace HossamFullAuth.ViewModels.Tenant;

public sealed class TenantOperationResult
{
    public bool Succeeded { get; init; }
    public IReadOnlyList<TenantOperationError> Errors { get; init; } = [];

    public static TenantOperationResult Success() => new() { Succeeded = true };

    public static TenantOperationResult Failure(IEnumerable<TenantOperationError> errors) =>
        new() { Errors = errors.ToList() };

    public static TenantOperationResult Failure(string field, string message) =>
        Failure([new TenantOperationError(field, message)]);
}

public sealed record TenantOperationError(string Field, string Message);
