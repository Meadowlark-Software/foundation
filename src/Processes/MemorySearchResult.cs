namespace Meadowlark.Foundation.Processes;

/// <summary>Represents the result of a search of a process's memory for a byte sequence.</summary>
/// <param name="Hits">The addresses of the matches, in address order.</param>
/// <param name="BytesScanned">The number of bytes read and searched.</param>
/// <param name="RegionsScanned">The number of regions walked.</param>
/// <param name="ChunksUnreadable">The number of chunks that could not be read and were skipped.</param>
/// <param name="StoppedAtBudget">A value indicating whether the regions held more bytes than the search's byte budget.</param>
/// <remarks>
/// A search that found nothing is evidence that the bytes are absent only if <see cref="ChunksUnreadable"/> is 0 and
/// <see cref="StoppedAtBudget"/> is <see langword="false"/>.
/// </remarks>
public sealed record MemorySearchResult(
    IReadOnlyList<nint> Hits,
    long BytesScanned,
    int RegionsScanned,
    int ChunksUnreadable,
    bool StoppedAtBudget)
{
    /// <summary>Gets the number of matches found.</summary>
    public int Count => Hits.Count;

    /// <inheritdoc/>
    public override string ToString() =>
        FormattableString.Invariant(
            $"{Count} hit(s) in {BytesScanned / (1024 * 1024)} MiB across {RegionsScanned} region(s){SearchResultText.Unreadable(ChunksUnreadable)}{SearchResultText.Truncated(StoppedAtBudget)}");
}
