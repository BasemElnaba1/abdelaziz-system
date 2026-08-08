using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.Options;

public sealed class InitialEmployeesOptions
{
    public const string SectionName = "InitialEmployees";

    [Required]
    [EmailAddress]
    public string Employee1Email { get; init; } = string.Empty;

    [Required]
    [MinLength(6)]
    public string Employee1Password { get; init; } = string.Empty;

    [Required]
    [EmailAddress]
    public string Employee2Email { get; init; } = string.Empty;

    [Required]
    [MinLength(6)]
    public string Employee2Password { get; init; } = string.Empty;
}
