using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.Options;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string Host { get; init; } = string.Empty;
    [Range(1, 65535)] public int Port { get; init; } = 587;
    public string UserName { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string FromName { get; init; } = "Real Estate Management";
    public bool EnableSsl { get; init; } = true;
}
