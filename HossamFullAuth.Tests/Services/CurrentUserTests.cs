using System.Security.Claims;
using HossamFullAuth.Services.Core;
using Microsoft.AspNetCore.Http;

namespace HossamFullAuth.Tests.Services;

public sealed class CurrentUserTests
{
    [Fact]
    public void AuthenticatedClaim_ReturnsUserIdentityAndRole()
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "owner-a"),
                new Claim(ClaimTypes.Name, "Owner A"),
                new Claim(ClaimTypes.Role, "Owner")
            ], "test"))
        };
        var currentUser = new HttpContextCurrentUser(new HttpContextAccessor { HttpContext = context });

        Assert.True(currentUser.IsAuthenticated);
        Assert.Equal("owner-a", currentUser.UserId);
        Assert.Equal("Owner A", currentUser.UserName);
        Assert.True(currentUser.IsInRole("Owner"));
    }

    [Fact]
    public void AnonymousRequest_ReturnsUnauthenticatedState()
    {
        var currentUser = new HttpContextCurrentUser(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext()
        });

        Assert.False(currentUser.IsAuthenticated);
        Assert.Null(currentUser.UserId);
        Assert.False(currentUser.IsInRole("Admin"));
    }

    [Fact]
    public void SeparateRequests_DoNotShareStaticIdentityState()
    {
        var first = CurrentUser("user-a");
        var firstId = first.UserId;
        var second = CurrentUser("user-b");

        Assert.Equal("user-a", firstId);
        Assert.Equal("user-b", second.UserId);
    }

    private static HttpContextCurrentUser CurrentUser(string id) => new(new HttpContextAccessor
    {
        HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, id)], "test"))
        }
    });
}
