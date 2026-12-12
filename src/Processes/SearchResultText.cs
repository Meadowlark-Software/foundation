namespace Meadowlark.Foundation.Processes;

/// <summary>The clauses a search result adds when it did not see the whole of what it was asked about.</summary>
/// <remarks>
/// They distinguish "the region does not hold it", "a page of the region was never read" and "the budget ran out
/// first".
/// </remarks>
public static class SearchResultText
{
    /// <summary>An empty string when nothing was skipped, and the count when something was.</summary>
    public static string Unreadable(int chunks) =>
        chunks == 0 ? string.Empty : FormattableString.Invariant($", {chunks} chunk(s) unreadable");

    /// <summary>An empty string unless the search stopped at its budget rather than at the end of memory.</summary>
    public static string Truncated(bool stopped) =>
        stopped ? ", stopped at its byte budget" : string.Empty;
}
