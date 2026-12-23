namespace Meadowlark.Foundation.Processes;

/// <summary>Provides a method that divides a search's regions and byte budget between workers.</summary>
/// <remarks>
/// The budget is applied in address order before the regions are divided, so a parallel search returns the same result
/// as a sequential one.
/// </remarks>
internal static class ScanSchedule
{
    /// <summary>
    /// Divides the regions the budget reaches into at most <paramref name="workers"/> contiguous shares of roughly equal
    /// bytes.
    /// </summary>
    /// <param name="regionLengths">The length of each region, in the order they are read.</param>
    /// <param name="maximumBytes">The number of bytes the whole search may read.</param>
    /// <param name="workers">The largest number of shares.</param>
    /// <returns>
    /// The shares, in region order, covering each region the budget reaches exactly once, or one empty share if there is
    /// nothing to read.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A region length is negative, or <paramref name="maximumBytes"/> or <paramref name="workers"/> is not positive.
    /// </exception>
    /// <remarks>The shares' budgets add up to at most <paramref name="maximumBytes"/>.</remarks>
    public static ScanShare[] For(IReadOnlyList<long> regionLengths, long maximumBytes, int workers)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(workers);

        var count = regionLengths.Count;
        var total = 0L;

        foreach (var length in regionLengths)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            total += length;
        }

        var budget = Math.Min(maximumBytes, total);

        // reached[i] is the number of budgeted bytes in the regions before region i. The budget can end inside a region,
        // and a region past it adds nothing.
        var reached = new long[count + 1];
        var last = -1;
        var left = budget;

        for (var index = 0; index < count; index++)
        {
            var taken = Math.Min(regionLengths[index], left);
            reached[index + 1] = reached[index] + taken;

            if (taken > 0)
            {
                last = index;
            }

            left -= taken;
        }

        if (last < 0)
        {
            // There are no regions, or all are empty. One empty share, rather than none, still runs a worker.
            return [new ScanShare(0, 0, 0)];
        }

        var inScope = last + 1;
        var shareCount = Math.Min(workers, inScope);
        var boundaries = new int[shareCount + 1];

        for (var index = 1; index < shareCount; index++)
        {
            // The boundary is the first one whose cumulative bytes reach the target, so shares follow bytes, not region
            // counts. It never moves backward, so each region is in exactly one share, but a share after a very large
            // region can be empty.
            var target = budget * index / shareCount;
            var region = boundaries[index - 1];

            while (region < last && reached[region] < target)
            {
                region++;
            }

            boundaries[index] = Math.Max(region, boundaries[index - 1]);
        }

        boundaries[shareCount] = inScope;

        var shares = new ScanShare[shareCount];

        for (var index = 0; index < shareCount; index++)
        {
            var first = boundaries[index];
            var end = boundaries[index + 1];

            // Each share's budget is the budgeted bytes of its own regions, so the budgets add up without rounding.
            shares[index] = new ScanShare(first, end - first, reached[end] - reached[first]);
        }

        return shares;
    }
}
