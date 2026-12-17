namespace Meadowlark.Foundation.Processes;

/// <summary>Represents one worker's share of a search: a contiguous run of regions and a byte budget.</summary>
/// <param name="FirstRegion">The index of the share's first region.</param>
/// <param name="RegionCount">The number of consecutive regions in the share.</param>
/// <param name="MaximumBytes">The number of bytes the share may read.</param>
public readonly record struct ScanShare(int FirstRegion, int RegionCount, long MaximumBytes)
{
    /// <summary>Gets a value indicating whether the share has nothing to read.</summary>
    public bool IsEmpty => RegionCount == 0 || MaximumBytes <= 0;

    /// <summary>Gets the number of regions in the share, which a worker that has found nothing may read.</summary>
    public int Whole => RegionCount;

    /// <summary>Gets the number of the share's regions a worker may read, given the hits it has found.</summary>
    /// <param name="regionLengths">The length of each region, indexed as <see cref="FirstRegion"/> is.</param>
    /// <param name="found">The number of hits the worker has found.</param>
    /// <param name="maximum">The number of hits the worker may find.</param>
    /// <returns>The number of regions the budget reaches, or 0 if <paramref name="found"/> has reached <paramref name="maximum"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="found"/> is negative.</exception>
    /// <remarks>
    /// A worker that has reached its maximum must stop, because <see cref="ChunkedScan"/> refuses a maximum of 0.
    /// </remarks>
    public int Reachable(IReadOnlyList<long> regionLengths, int found, int maximum)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(found);

        if (found >= maximum || MaximumBytes <= 0)
        {
            return 0;
        }

        var remaining = MaximumBytes;
        var reachable = 0;

        while (reachable < RegionCount && remaining > 0)
        {
            remaining -= regionLengths[FirstRegion + reachable];
            reachable++;
        }

        return reachable;
    }
}
