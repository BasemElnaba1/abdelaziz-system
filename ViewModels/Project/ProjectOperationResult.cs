namespace HossamFullAuth.ViewModels.Project;

public sealed class ProjectOperationResult
{
    public bool Succeeded { get; init; }
    public IReadOnlyList<ProjectOperationError> Errors { get; init; } = [];

    public static ProjectOperationResult Success() => new() { Succeeded = true };

    public static ProjectOperationResult Failure(IEnumerable<ProjectOperationError> errors) =>
        new() { Errors = errors.ToList() };

    public static ProjectOperationResult Failure(string field, string message) =>
        Failure([new ProjectOperationError(field, message)]);
}

public sealed record ProjectOperationError(string Field, string Message);
