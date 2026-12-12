namespace Meadowlark.Foundation.Processes;

/// <summary>What a child search found, and how much it looked at.</summary>
/// <param name="Hits">The candidate children, in address order.</param>
/// <param name="BytesScanned">How many bytes were read and searched.</param>
/// <param name="RegionsScanned">How many regions were walked.</param>
/// <param name="ChunksUnreadable">How many chunks could not be read and were skipped.</param>
/// <param name="StoppedAtBudget">Whether the search ran out of budget before it ran out of memory.</param>
public sealed record ChildSearchResult(
    IReadOnlyList<ChildHit> Hits,
    long BytesScanned,
    int RegionsScanned,
    int ChunksUnreadable,
    bool StoppedAtBudget)
{
    /// <summary>How many were found.</summary>
    public int Count => Hits.Count;

    /// <inheritdoc/>
    public override string ToString() =>
        FormattableString.Invariant(
            $"{Count} child(ren) in {BytesScanned / (1024 * 1024)} MiB across {RegionsScanned} region(s){SearchResultText.Unreadable(ChunksUnreadable)}{SearchResultText.Truncated(StoppedAtBudget)}");
}
