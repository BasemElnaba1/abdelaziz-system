using System.ComponentModel.DataAnnotations;

namespace HossamFullAuth.Options;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    [Required]
    public string RootPath { get; init; } = "App_Data/Attachments";

    [Range(1, long.MaxValue)]
    public long MaxFileSizeBytes { get; init; } = 10 * 1024 * 1024;

    public string[] AllowedExtensions { get; init; } = [".pdf", ".jpg", ".jpeg", ".png", ".webp"];
}
