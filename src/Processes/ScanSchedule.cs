namespace Meadowlark.Foundation.Processes;

/// <summary>Provides a method that divides a search's regions and byte budget between workers.</summary>
/// <remarks>
/// The budget is applied in address order before the regions are divided, so a parallel search returns the same result
/// as a sequential one.
/// </remarks>
public static class ScanSchedule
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

        // How many bytes of each region the budget reaches, as a running total: this is the address-order
        // prefix, and the region it ends inside is only partly covered. A region the budget does not reach
        // contributes nothing, which is what keeps the schedule from reading past the cap.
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
            // Nothing is in scope: an empty region list, or one whose every entry is empty. A single empty
            // share is the honest answer — zero shares would be indistinguishable from a search that was
            // never asked to run.
            return [new ScanShare(0, 0, 0)];
        }

        var inScope = last + 1;
        var shareCount = Math.Min(workers, inScope);
        var boundaries = new int[shareCount + 1];

        for (var index = 1; index < shareCount; index++)
        {
            // The boundary is the first region whose bytes reach this worker's cumulative target, so a
            // share's size follows the bytes rather than the count. It never moves backwards, which is what
            // keeps one very large region from leaving the shares after it empty.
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

            // A share's budget is the bytes its own regions contribute to the prefix, so the budgets sum to
            // the budget by construction and no proportional arithmetic can round a byte away.
            shares[index] = new ScanShare(first, end - first, reached[end] - reached[first]);
        }

        return shares;
    }
}
