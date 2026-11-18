using HossamFullAuth.Services.FileStorage;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.Tests.Infrastructure;

public sealed class FakeFileStorageService : IFileStorageService
{
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.Ordinal);

    public string Save(IFormFile file, string category)
    {
        var key = $"{category}/{Guid.NewGuid():N}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
        using var stream = new MemoryStream();
        file.CopyTo(stream);
        _files[key] = stream.ToArray();
        return key;
    }

    public StoredFile? OpenRead(string storageKey) => _files.TryGetValue(storageKey, out var content)
        ? new StoredFile(new MemoryStream(content), "application/octet-stream", Path.GetFileName(storageKey))
        : null;

    public bool Exists(string storageKey) => _files.ContainsKey(storageKey);

    public void Delete(string storageKey) => _files.Remove(storageKey);
}
