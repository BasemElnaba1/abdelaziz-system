namespace HossamFullAuth.Options;

public sealed class InitialEmployeesOptions
{
    public const string SectionName = "InitialEmployees";

    public string Employee1Email { get; init; } = string.Empty;

    public string Employee1Password { get; init; } = string.Empty;

    public string Employee2Email { get; init; } = string.Empty;

    public string Employee2Password { get; init; } = string.Empty;
}
