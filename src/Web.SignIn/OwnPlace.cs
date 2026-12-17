namespace Meadowlark.Foundation.Web.SignIn;

// Static because it holds only a pure function.

/// <summary>Provides a check of whether an address is on this site, to return a person to after sign-in.</summary>
internal static class OwnPlace
{
    /// <summary>
    /// Determines whether <paramref name="place"/> is a root-relative path that a browser would not read as another host,
    /// such as <c>//evil.example</c> or <c>/\evil.example</c>.
    /// </summary>
    /// <remarks>
    /// Browsers drop tabs and line breaks from an address, which could turn <c>/\t/</c> into <c>//</c>, so control
    /// characters and spaces are rejected too.
    /// </remarks>
    public static bool Is(string place) =>
        place.StartsWith('/', StringComparison.Ordinal)
        && !place.StartsWith("//", StringComparison.Ordinal)
        && !place.StartsWith("/\\", StringComparison.Ordinal)
        && !place.Any(character => character <= ' ' || character == '\u007f');
}
