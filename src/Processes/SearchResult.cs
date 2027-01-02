namespace Meadowlark.Foundation.Processes;

/// <summary>Represents the result of a search of a process's memory.</summary>
/// <typeparam name="THit">
/// What the search finds: an address for a byte sequence, a <see cref="PointerHit"/>, or a <see cref="ChildHit"/>.
/// </typeparam>
/// <param name="Hits">What the search found, in address order.</param>
/// <param name="BytesScanned">The number of bytes read and searched.</param>
/// <param name="RegionsScanned">The number of regions walked.</param>
/// <param name="ChunksUnreadable">The number of chunks that could not be read and were skipped.</param>
/// <param name="StoppedAtBudget">A value indicating whether the regions held more bytes than the search's byte budget.</param>
/// <remarks>
/// A search that found nothing is evidence that there is nothing to find only if <see cref="ChunksUnreadable"/> is 0 and
/// <see cref="StoppedAtBudget"/> is <see langword="false"/>.
/// </remarks>
public sealed record SearchResult<THit>(
    IReadOnlyList<THit> Hits,
    long BytesScanned,
    int RegionsScanned,
    int ChunksUnreadable,
    bool StoppedAtBudget)
{
    /// <summary>Gets the number of hits.</summary>
    public int Count => Hits.Count;

    /// <summary>Formats the counts of the search, and says so if it did not read everything it was asked to.</summary>
    /// <returns>A text such as <c>2 hit(s) in 64 MiB across 9 region(s), 3 chunk(s) unreadable</c>.</returns>
    public override string ToString()
    {
        var unreadable = ChunksUnreadable == 0 ? string.Empty : FormattableString.Invariant($", {ChunksUnreadable} chunk(s) unreadable");
        var stopped = StoppedAtBudget ? ", stopped at its byte budget" : string.Empty;
        return FormattableString.Invariant(
            $"{Count} hit(s) in {BytesScanned / (1024 * 1024)} MiB across {RegionsScanned} region(s){unreadable}{stopped}");
    }
}
