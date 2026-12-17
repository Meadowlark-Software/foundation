namespace Meadowlark.Foundation.Processes;

/// <summary>Provides the clauses a search result's text adds when the search did not read everything it was asked to.</summary>
public static class SearchResultText
{
    /// <summary>Formats the number of unreadable chunks.</summary>
    /// <param name="chunks">The number of unreadable chunks.</param>
    /// <returns>A clause such as <c>, 3 chunk(s) unreadable</c>, or an empty string if <paramref name="chunks"/> is 0.</returns>
    public static string Unreadable(int chunks) =>
        chunks == 0 ? string.Empty : FormattableString.Invariant($", {chunks} chunk(s) unreadable");

    /// <summary>Formats whether a search stopped at its byte budget.</summary>
    /// <param name="stopped">A value indicating whether the search stopped at its byte budget.</param>
    /// <returns>A clause saying the search stopped at its budget, or an empty string if <paramref name="stopped"/> is <see langword="false"/>.</returns>
    public static string Truncated(bool stopped) =>
        stopped ? ", stopped at its byte budget" : string.Empty;
}
