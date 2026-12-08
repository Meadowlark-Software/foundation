namespace Meadowlark.Foundation.Web.SignIn;

/// <summary>Whether an address is a place on this site, to send a person back to once they have signed in.</summary>
/// <remarks>Static because it holds only a pure function.</remarks>
internal static class OwnPlace
{
    /// <summary>
    /// Whether <paramref name="place"/> is a path from the site's root, and not one a browser would read as another host:
    /// <c>//evil.example</c> or <c>/\evil.example</c>. A browser drops tabs and line breaks from an address, which could
    /// turn <c>/\t/</c> into <c>//</c>, so a control character or a space is refused too.
    /// </summary>
    public static bool Is(string place) =>
        place.StartsWith('/', StringComparison.Ordinal)
        && !place.StartsWith("//", StringComparison.Ordinal)
        && !place.StartsWith("/\\", StringComparison.Ordinal)
        && !place.Any(character => character <= ' ' || character == '\u007f');
}
