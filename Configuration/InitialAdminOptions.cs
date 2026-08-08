using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.Options;

public sealed class InitialAdminOptions
{
    public const string SectionName = "InitialAdmin";

    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    [MinLength(3)]
    public string UserName { get; init; } = string.Empty;

    [Required]
    public string FullName { get; init; } = string.Empty;

    [Required]
    [MinLength(12)]
    public string Password { get; init; } = string.Empty;
}
