using System.Security.Claims;

namespace Meadowlark.Foundation.Hosting;

// Static because extension methods must be.

/// <summary>Provides extension methods that identify a signed-in person.</summary>
public static class PersonClaims
{
    /// <summary>Gets the key that identifies a signed-in person.</summary>
    /// <param name="principal">The principal to read.</param>
    /// <returns>
    /// The <see cref="ClaimTypes.NameIdentifier"/> claim, such as an OpenID Connect provider's <c>sub</c>, or else the
    /// <see cref="ClaimTypes.Name"/> claim; or <see langword="null"/> if the principal has neither.
    /// </returns>
    /// <remarks>
    /// Store a person's data under this key, not under their name alone, so two people with the same name never share data
    /// and a renamed person keeps theirs.
    /// </remarks>
    public static string? PersonKey(this ClaimsPrincipal principal) =>
        principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.Identity?.Name;

    /// <summary>Gets the key that identifies a signed-in person, for an endpoint that requires one.</summary>
    /// <param name="principal">The principal to read.</param>
    /// <returns>The key, as <see cref="PersonKey"/> returns it.</returns>
    /// <exception cref="InvalidOperationException"><paramref name="principal"/> has neither claim, so no one is signed in.</exception>
    public static string RequiredPersonKey(this ClaimsPrincipal principal) =>
        principal.PersonKey()
        ?? throw new InvalidOperationException(
            "The principal has neither a NameIdentifier nor a Name claim, so no one is signed in; an endpoint that reads the person needs a signed-in one.");
}
