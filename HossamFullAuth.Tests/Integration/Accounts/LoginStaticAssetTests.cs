using System.Net;
using HossamFullAuth.Tests.Infrastructure;

namespace HossamFullAuth.Tests.Integration.Accounts;

public sealed class LoginStaticAssetTests
{
    [Theory]
    [InlineData("/css/app.css", "text/css")]
    [InlineData("/images/brand-logo.svg", "image/svg+xml")]
    public async Task LoginAssets_AreAvailableWithoutAuthentication(
        string path,
        string expectedContentType)
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateUnauthenticatedClient();

        var response = await client.GetAsync(path);
        var content = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expectedContentType, response.Content.Headers.ContentType?.MediaType);
        Assert.NotEmpty(content);
    }
}
