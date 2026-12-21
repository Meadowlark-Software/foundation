using System.Security.Claims;

namespace Meadowlark.Foundation.Web.Testing;

// Static because it only builds principals; it holds no state.

/// <summary>Provides signed-in principals for tests, with the claims Foundation's sign-in gives a person.</summary>
public static class TestPeople
{
    /// <summary>The authentication type of the principals this class builds.</summary>
    public const string AuthenticationType = "Test";

    /// <summary>
    /// Creates a principal signed in as the given person, such as for a controller's <c>HttpContext.User</c> in a unit test.
    /// </summary>
    /// <param name="key">The person's <c>NameIdentifier</c> claim, which <c>PersonKey()</c> reads first, or <see langword="null"/> to omit it.</param>
    /// <param name="name">The person's <c>Name</c> claim, or <see langword="null"/> to omit it.</param>
    /// <param name="roles">The person's <c>Role</c> claims, or <see langword="null"/> for none.</param>
    /// <param name="claims">Additional claims, such as an app-specific ID that the code under test reads, or <see langword="null"/>.</param>
    /// <returns>A principal with one authenticated identity, whose <c>Identity.Name</c> and <c>IsInRole</c> read those claims.</returns>
    /// <exception cref="ArgumentException">Neither <paramref name="key"/> nor <paramref name="name"/> is given.</exception>
    /// <remarks>
    /// As with Foundation's sign-in, <c>PersonKey()</c> returns <paramref name="key"/>, or <paramref name="name"/> without
    /// one. Roles that <c>AddPersonRoles</c> would add on a request are not added; pass them as <paramref name="roles"/>.
    /// </remarks>
    public static ClaimsPrincipal SignedIn(
        string? key = null, string? name = null, IReadOnlyCollection<string>? roles = null, IReadOnlyCollection<Claim>? claims = null)
    {
        if (string.IsNullOrEmpty(key) && string.IsNullOrEmpty(name))
        {
            throw new ArgumentException("A person needs a key, a name or both; a request from no one has an empty ClaimsPrincipal.", nameof(key));
        }

        var given = new List<Claim>();
        if (!string.IsNullOrEmpty(key))
        {
            given.Add(new Claim(ClaimTypes.NameIdentifier, key));
        }

        if (!string.IsNullOrEmpty(name))
        {
            given.Add(new Claim(ClaimTypes.Name, name));
        }

        given.AddRange((roles ?? []).Select(role => new Claim(ClaimTypes.Role, role)));
        given.AddRange(claims ?? []);
        return new ClaimsPrincipal(new ClaimsIdentity(given, AuthenticationType, ClaimTypes.Name, ClaimTypes.Role));
    }
}
