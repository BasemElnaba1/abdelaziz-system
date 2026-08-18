namespace HossamFullAuth.ViewModels.Owner;

public sealed class OwnerOperationResult
{
    public bool Succeeded { get; init; }
    public int? OwnerId { get; init; }
    public string? ActivationUserId { get; init; }
    public string? ActivationToken { get; init; }
    public IReadOnlyList<OwnerOperationError> Errors { get; init; } = [];

    public static OwnerOperationResult Failure(params OwnerOperationError[] errors) =>
        new() { Errors = errors };
}

public sealed record OwnerOperationError(string Field, string Message);
