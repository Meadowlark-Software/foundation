namespace Meadowlark.Foundation.Web.SignIn;

// Static because it only computes its result from its arguments.

/// <summary>Provides a method that checks whether an address to return a person to after sign-in is on this site.</summary>
internal static class OwnPlace
{
    /// <summary>
    /// Determines whether <paramref name="place"/> is a root-relative path that a browser would not treat as another host,
    /// as it would <c>//evil.example</c> or <c>/\evil.example</c>.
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
