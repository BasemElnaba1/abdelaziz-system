using HossamFullAuth.Options;
using HossamFullAuth.Services.FileStorage;
using HossamFullAuth.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HossamFullAuth.Tests.Integration.Files;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"hossam-phase7-{Guid.NewGuid():N}");

    [Theory]
    [InlineData("document.pdf", "application/pdf", "%PDF-1.7\n")]
    [InlineData("photo.jpg", "image/jpeg", "\u00ff\u00d8\u00ffsample")]
    [InlineData("image.webp", "image/webp", "RIFF1234WEBPsample")]
    [InlineData("image.jpeg", "image/jpeg", "\u00ff\u00d8\u00ffsample")]
    [InlineData("image.png", "image/png", "\u0089PNG\r\n\u001a\nsample")]
    public void Save_ValidBusinessDocument_UsesGeneratedServerName(
        string fileName,
        string contentType,
        string text)
    {
        var service = CreateService();
        var file = FormFile(fileName, contentType, System.Text.Encoding.Latin1.GetBytes(text));

        var key = service.Save(file, "contracts");

        Assert.StartsWith("contracts/", key, StringComparison.Ordinal);
        Assert.NotEqual($"contracts/{fileName}", key);
        Assert.True(service.Exists(key));
        using var stored = service.OpenRead(key)?.Stream;
        Assert.NotNull(stored);
    }

    [Fact]
    public void Save_DisallowedExtension_IsRejected()
    {
        var exception = Assert.Throws<FileValidationException>(() =>
            CreateService().Save(FormFile("payload.exe", "application/octet-stream", [0x4d, 0x5a]), "contracts"));

        Assert.Equal("This file type is not allowed.", exception.Message);
    }

    [Fact]
    public void Save_MisleadingPdfExtension_IsRejected()
    {
        var exception = Assert.Throws<FileValidationException>(() =>
            CreateService().Save(FormFile("fake.pdf", "application/pdf", "not a pdf"u8.ToArray()), "contracts"));

        Assert.Equal("The file appears to be invalid.", exception.Message);
    }

    [Theory]
    [InlineData("image/webp", "RIFF1234WAVE")]
    [InlineData("image/webp", "RIFF")]
    [InlineData("image/png", "RIFF1234WEBPsample")]
    public void Save_InvalidWebpSignatureOrMime_IsRejected(string mime, string content)
    {
        Assert.Throws<FileValidationException>(() => CreateService().Save(
            FormFile("image.webp", mime, System.Text.Encoding.ASCII.GetBytes(content)), "property-images"));
    }

    [Fact]
    public void Save_OversizedFile_IsRejected()
    {
        var exception = Assert.Throws<FileValidationException>(() =>
            CreateService(maxBytes: 8).Save(
                FormFile("large.pdf", "application/pdf", "%PDF-123456"u8.ToArray()), "contracts"));

        Assert.Equal("The file is too large.", exception.Message);
    }

    [Theory]
    [InlineData("../auth.db")]
    [InlineData("/etc/passwd")]
    [InlineData("contracts/../../auth.db")]
    public void OpenRead_PathTraversalOrAbsolutePath_IsRejected(string key)
    {
        var service = CreateService();

        Assert.Null(service.OpenRead(key));
        Assert.False(service.Exists(key));
    }

    private LocalFileStorageService CreateService(long maxBytes = 1024) => new(
        new TestWebHostEnvironment(_root),
        Microsoft.Extensions.Options.Options.Create(new FileStorageOptions
        {
            RootPath = "private",
            MaxFileSizeBytes = maxBytes,
            AllowedExtensions = [".pdf", ".jpg", ".jpeg", ".png", ".webp"]
        }),
        NullLogger<LocalFileStorageService>.Instance);

    private static FormFile FormFile(string name, string contentType, byte[] content)
    {
        var stream = new MemoryStream(content);
        return new FormFile(stream, 0, stream.Length, "file", name)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
