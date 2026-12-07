using System.Security.Claims;

namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class PersonClaimsTests
{
    [Fact]
    public void APersonIsKnownByTheirNameIdentifierBeforeTheirName()
    {
        var person = Principal(new Claim(ClaimTypes.NameIdentifier, "4f1c2a9e"), new Claim(ClaimTypes.Name, "Ada"));

        Assert.Equal("4f1c2a9e", person.PersonKey());
        Assert.Equal("4f1c2a9e", person.RequiredPersonKey());
    }

    [Fact]
    public void APersonWithNoNameIdentifierIsKnownByTheirName()
    {
        var person = Principal(new Claim(ClaimTypes.Name, "Ada"));

        Assert.Equal("Ada", person.PersonKey());
    }

    [Fact]
    public void NoOneHasNoKeyAndAnEndpointThatNeedsOneIsTold()
    {
        var no = new ClaimsPrincipal(new ClaimsIdentity());

        Assert.Null(no.PersonKey());
        var error = Assert.Throws<InvalidOperationException>(() => no.RequiredPersonKey());
        Assert.Contains("no one is signed in", error.Message, StringComparison.Ordinal);
    }

    private static ClaimsPrincipal Principal(params Claim[] claims) => new(new ClaimsIdentity(claims, "Test", ClaimTypes.Name, ClaimTypes.Role));
}
