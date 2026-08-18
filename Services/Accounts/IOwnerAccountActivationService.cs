namespace HossamFullAuth.Services.Accounts;

public interface IOwnerAccountActivationService
{
    Task<bool> CanActivate(string userId, string token);
    Task<bool> IsUsableOwnerPortalUser(string userId);
    Task<OwnerAccountActivationResult> Activate(string userId, string token, string password);
}

public sealed record OwnerAccountActivationResult(
    bool Succeeded,
    bool Invalid,
    IReadOnlyList<string> Errors)
{
    public static OwnerAccountActivationResult Success() => new(true, false, []);
    public static OwnerAccountActivationResult InvalidRequest() => new(false, true, []);
    public static OwnerAccountActivationResult Failure(IEnumerable<string> errors) =>
        new(false, false, errors.ToList());
}
