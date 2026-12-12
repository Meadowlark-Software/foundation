namespace Meadowlark.Foundation.Processes;

/// <summary>One worker's share of a search: a contiguous run of regions and a byte budget.</summary>
/// <param name="FirstRegion">The index of the first region in the share.</param>
/// <param name="RegionCount">How many consecutive regions the share covers.</param>
/// <param name="MaximumBytes">How many bytes this share may read before it stops.</param>
/// <remarks>Contiguous, so one worker reads its share in address order with one buffer.</remarks>
public readonly record struct ScanShare(int FirstRegion, int RegionCount, long MaximumBytes)
{
    /// <summary>Whether this share has nothing to do.</summary>
    public bool IsEmpty => RegionCount == 0 || MaximumBytes <= 0;

    /// <summary>How many regions a worker may still read: the whole share when nothing has been found.</summary>
    public int Whole => RegionCount;

    /// <summary>
    /// How many of this share's regions a worker may read given what it has already found.
    /// </summary>
    /// <param name="regionLengths">The region sizes, indexed as <see cref="ScanShare"/> indexes them.</param>
    /// <param name="found">How many hits this worker has already collected.</param>
    /// <param name="maximum">How many hits this worker may collect.</param>
    /// <remarks>
    /// A worker with its quota must stop: every <c>ChunkedScan</c> entry point refuses a maximum of zero, and a throw from a
    /// parallel body kills the run.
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
