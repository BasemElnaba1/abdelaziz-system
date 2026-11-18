using HossamFullAuth.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HossamFullAuth.Services.FileStorage;

public sealed class LocalFileStorageService : IFileStorageService
{
    private static readonly IReadOnlyDictionary<string, string[]> ContentTypes =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = ["application/pdf"],
            [".jpg"] = ["image/jpeg"],
            [".jpeg"] = ["image/jpeg"],
            [".png"] = ["image/png"],
            [".webp"] = ["image/webp"]
        };

    private readonly string _contentRoot;
    private readonly string _storageRoot;
    private readonly string[] _legacyRoots;
    private readonly FileStorageOptions _options;
    private readonly HashSet<string> _allowedExtensions;
    private readonly ILogger<LocalFileStorageService> _logger;

    public LocalFileStorageService(
        IWebHostEnvironment environment,
        IOptions<FileStorageOptions> options,
        ILogger<LocalFileStorageService> logger)
    {
        _contentRoot = Path.GetFullPath(environment.ContentRootPath);
        _options = options.Value;
        _storageRoot = ResolveConfiguredRoot(_options.RootPath, _contentRoot);
        var webRoot = Path.GetFullPath(
            environment.WebRootPath ?? Path.Combine(_contentRoot, "wwwroot"));
        if (string.Equals(_storageRoot, webRoot, StringComparison.OrdinalIgnoreCase)
            || IsInside(_storageRoot, webRoot))
        {
            throw new InvalidOperationException(
                "Private attachment storage must be configured outside the web root.");
        }

        _legacyRoots =
        [
            Path.Combine(_contentRoot, "Attachments"),
            Path.Combine(webRoot, "Attachments")
        ];
        _allowedExtensions = _options.AllowedExtensions
            .Select(NormalizeExtension)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        _logger = logger;
    }

    public string Save(IFormFile file, string category)
    {
        ArgumentNullException.ThrowIfNull(file);
        var extension = Validate(file);
        var safeCategory = NormalizeCategory(category);
        var storageKey = $"{safeCategory}/{Guid.NewGuid():N}{extension}";
        var physicalPath = ResolveManagedPath(storageKey);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(physicalPath)!);
            using var destination = new FileStream(
                physicalPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None);
            file.CopyTo(destination);
            return storageKey;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            try
            {
                File.Delete(physicalPath);
            }
            catch (Exception cleanupException) when (cleanupException is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(cleanupException,
                    "Unable to clean up incomplete attachment {StorageKey}.", storageKey);
            }

            _logger.LogError(exception, "Unable to save attachment {StorageKey}.", storageKey);
            throw new IOException("The attachment could not be stored.", exception);
        }
    }

    public StoredFile? OpenRead(string storageKey)
    {
        if (!TryResolveReadPath(storageKey, out var physicalPath))
        {
            return null;
        }

        try
        {
            if (!File.Exists(physicalPath))
            {
                return null;
            }

            var extension = Path.GetExtension(physicalPath).ToLowerInvariant();
            var contentType = ContentTypes.TryGetValue(extension, out var values)
                ? values[0]
                : "application/octet-stream";
            return new StoredFile(
                new FileStream(physicalPath, FileMode.Open, FileAccess.Read, FileShare.Read),
                contentType,
                Path.GetFileName(physicalPath));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(exception, "Unable to open attachment {StorageKey}.", storageKey);
            throw new IOException("The attachment could not be read.", exception);
        }
    }

    public bool Exists(string storageKey) =>
        TryResolveReadPath(storageKey, out var physicalPath) && File.Exists(physicalPath);

    public void Delete(string storageKey)
    {
        if (!TryResolveManagedPath(storageKey, out var physicalPath))
        {
            return;
        }

        try
        {
            if (File.Exists(physicalPath))
            {
                File.Delete(physicalPath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "Unable to clean up attachment {StorageKey}.", storageKey);
        }
    }

    private string Validate(IFormFile file)
    {
        if (file.Length <= 0)
        {
            throw new FileValidationException("The file is empty.");
        }

        if (file.Length > _options.MaxFileSizeBytes)
        {
            throw new FileValidationException("The file is too large.");
        }

        var extension = NormalizeExtension(Path.GetExtension(file.FileName));
        if (!_allowedExtensions.Contains(extension) || !ContentTypes.ContainsKey(extension))
        {
            throw new FileValidationException("This file type is not allowed.");
        }

        if (!ContentTypes[extension].Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
        {
            throw new FileValidationException("The file content type does not match its extension.");
        }

        using var stream = file.OpenReadStream();
        Span<byte> header = stackalloc byte[12];
        var bytesRead = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        if (!HasExpectedSignature(extension, header[..bytesRead]))
        {
            throw new FileValidationException("The file appears to be invalid.");
        }

        return extension;
    }

    private static bool HasExpectedSignature(string extension, ReadOnlySpan<byte> header) => extension switch
    {
        ".pdf" => header.Length >= 5 && header[..5].SequenceEqual("%PDF-"u8),
        ".jpg" or ".jpeg" => header.Length >= 3
                             && header[0] == 0xff
                             && header[1] == 0xd8
                             && header[2] == 0xff,
        ".png" => header.Length >= 8
                  && header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }),
        ".webp" => header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8),
        _ => false
    };

    private bool TryResolveReadPath(string storageKey, out string physicalPath)
    {
        if (TryResolveManagedPath(storageKey, out physicalPath))
        {
            return true;
        }

        return TryResolveLegacyPath(storageKey, out physicalPath);
    }

    private bool TryResolveManagedPath(string storageKey, out string physicalPath)
    {
        physicalPath = string.Empty;
        if (!IsSafeRelativePath(storageKey) || storageKey.StartsWith("~/", StringComparison.Ordinal))
        {
            return false;
        }

        var candidate = Path.GetFullPath(Path.Combine(
            _storageRoot,
            storageKey.Replace('/', Path.DirectorySeparatorChar)));
        if (!IsInside(candidate, _storageRoot))
        {
            return false;
        }

        physicalPath = candidate;
        return true;
    }

    private bool TryResolveLegacyPath(string storageKey, out string physicalPath)
    {
        physicalPath = string.Empty;
        const string legacyPrefix = "~/Attachments/";
        if (string.IsNullOrWhiteSpace(storageKey)
            || !storageKey.StartsWith(legacyPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var relative = storageKey[legacyPrefix.Length..].Replace('\\', '/');
        if (!IsSafeRelativePath(relative))
        {
            return false;
        }

        foreach (var root in _legacyRoots)
        {
            var fullRoot = Path.GetFullPath(root);
            var candidate = Path.GetFullPath(Path.Combine(
                fullRoot,
                relative.Replace('/', Path.DirectorySeparatorChar)));
            if (IsInside(candidate, fullRoot) && File.Exists(candidate))
            {
                physicalPath = candidate;
                return true;
            }
        }

        return false;
    }

    private string ResolveManagedPath(string storageKey) =>
        TryResolveManagedPath(storageKey, out var path)
            ? path
            : throw new InvalidOperationException("The generated storage key is invalid.");

    private static bool IsSafeRelativePath(string path) =>
        !string.IsNullOrWhiteSpace(path)
        && !Path.IsPathRooted(path)
        && !path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => segment is "." or "..");

    private static bool IsInside(string candidate, string root) =>
        candidate.StartsWith(
            Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    private static string NormalizeCategory(string category)
    {
        if (string.IsNullOrWhiteSpace(category)
            || category.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '-'))
        {
            throw new ArgumentException("The attachment category is invalid.", nameof(category));
        }

        return category.ToLowerInvariant();
    }

    private static string NormalizeExtension(string extension) =>
        string.IsNullOrWhiteSpace(extension)
            ? string.Empty
            : extension.StartsWith('.')
                ? extension.ToLowerInvariant()
                : $".{extension.ToLowerInvariant()}";

    private static string ResolveConfiguredRoot(string configuredPath, string contentRoot)
    {
        var path = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(contentRoot, configuredPath);
        return Path.GetFullPath(path);
    }
}
