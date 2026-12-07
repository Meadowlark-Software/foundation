using System.Security.Claims;

namespace Meadowlark.Foundation.Hosting;

/// <summary>Who a signed-in person is, read the one way their sessions, rate limits and data agree on.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class PersonClaims
{
    /// <summary>
    /// The key <paramref name="principal"/> is known by: their <see cref="ClaimTypes.NameIdentifier"/> claim, such as an
    /// OpenID Connect provider's <c>sub</c>, else their <see cref="ClaimTypes.Name"/>; null for no one. Keep a person's
    /// data under it, never under their name alone, so two people of the same name never share it and a renamed person
    /// keeps theirs.
    /// </summary>
    public static string? PersonKey(this ClaimsPrincipal principal) =>
        principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.Identity?.Name;

    /// <summary>
    /// The key <paramref name="principal"/> is known by, as <see cref="PersonKey"/> reads it, for an endpoint that needs a
    /// signed-in person, as every endpoint does unless it allows anonymous requests.
    /// </summary>
    /// <exception cref="InvalidOperationException">The principal has neither claim, so no one is signed in.</exception>
    public static string RequiredPersonKey(this ClaimsPrincipal principal) =>
        principal.PersonKey()
        ?? throw new InvalidOperationException(
            "The principal has neither a NameIdentifier nor a Name claim, so no one is signed in; an endpoint that reads the person needs a signed-in one.");
}
