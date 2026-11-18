using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.Services.FileStorage;

public interface IFileStorageService
{
    string Save(IFormFile file, string category);

    StoredFile? OpenRead(string storageKey);

    bool Exists(string storageKey);

    void Delete(string storageKey);
}

public sealed record StoredFile(
    Stream Stream,
    string ContentType,
    string FileName);

public sealed class FileValidationException(string message) : Exception(message);
