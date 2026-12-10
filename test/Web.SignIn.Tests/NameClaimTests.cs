using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.SignIn.Tests;

/// <summary>Which of the ID token's claims the session keeps as the person's name.</summary>
public sealed class NameClaimTests
{
    private const string Subject = "person-1";
    private const string Name = "Ada Lovelace";
    private const string Email = "ada@example.com";

    [Fact]
    public void TheNameClaimIsKeptAsTheName()
    {
        var kept = Keep(new OpenIdSignInSettings(), ("name", Name), ("preferred_username", Email));

        Assert.Equal(Name, kept.FindFirstValue(ClaimTypes.Name));
    }

    [Fact]
    public void TheNameClaimWinsOverTheFallback()
    {
        var kept = Keep(new OpenIdSignInSettings { FallbackNameClaim = "preferred_username" }, ("name", Name), ("preferred_username", Email));

        Assert.Equal(Name, kept.FindFirstValue(ClaimTypes.Name));
    }

    [Fact]
    public void WithoutTheNameClaimAndNoFallbackThePersonHasNoNameAndTheEmailIsNotKept()
    {
        var kept = Keep(new OpenIdSignInSettings(), ("preferred_username", Email));

        Assert.Null(kept.FindFirst(ClaimTypes.Name));
        Assert.Equal(Subject, kept.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.DoesNotContain(kept.Claims, claim => claim.Value == Email);
    }

    [Fact]
    public void WithoutTheNameClaimTheFallbackIsKeptWhenSet()
    {
        var kept = Keep(new OpenIdSignInSettings { FallbackNameClaim = "preferred_username" }, ("preferred_username", Email));

        Assert.Equal(Email, kept.FindFirstValue(ClaimTypes.Name));
    }

    private static ClaimsPrincipal Keep(OpenIdSignInSettings settings, params (string Type, string Value)[] claims)
    {
        var token = new ClaimsPrincipal(new ClaimsIdentity(
            claims.Select(claim => new Claim(claim.Type, claim.Value)).Prepend(new Claim("sub", Subject)), "AuthenticationTypes.Federation"));
        var scheme = new AuthenticationScheme(OpenIdConnectDefaults.AuthenticationScheme, null, typeof(OpenIdConnectHandler));
        var context = new TokenValidatedContext(new DefaultHttpContext(), scheme, new OpenIdConnectOptions(), token, new AuthenticationProperties());

        settings.KeepKeyAndName(context);

        Assert.NotNull(context.Principal);
        return context.Principal;
    }
}
