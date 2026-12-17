namespace Meadowlark.Foundation.Processes;

/// <summary>Represents the result of a search of a process's memory for child structures.</summary>
/// <param name="Hits">The candidate children, in address order.</param>
/// <param name="BytesScanned">The number of bytes read and searched.</param>
/// <param name="RegionsScanned">The number of regions walked.</param>
/// <param name="ChunksUnreadable">The number of chunks that could not be read and were skipped.</param>
/// <param name="StoppedAtBudget">A value indicating whether the search reached its byte budget before the end of memory.</param>
public sealed record ChildSearchResult(
    IReadOnlyList<ChildHit> Hits,
    long BytesScanned,
    int RegionsScanned,
    int ChunksUnreadable,
    bool StoppedAtBudget)
{
    /// <summary>Gets the number of children found.</summary>
    public int Count => Hits.Count;

    /// <inheritdoc/>
    public override string ToString() =>
        FormattableString.Invariant(
            $"{Count} child(ren) in {BytesScanned / (1024 * 1024)} MiB across {RegionsScanned} region(s){SearchResultText.Unreadable(ChunksUnreadable)}{SearchResultText.Truncated(StoppedAtBudget)}");
}
