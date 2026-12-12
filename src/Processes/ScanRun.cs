namespace Meadowlark.Foundation.Processes;

/// <summary>
/// Runs one worker per share, concurrently when there is more than one, and merges what they found into
/// one answer in address order.
/// </summary>
/// <remarks>A single share runs inline, with no thread pool and no merge.</remarks>
public static class ScanRun
{
    /// <summary>Runs a worker per share and merges the parts into one answer in address order.</summary>
    /// <param name="shares">The division <see cref="ScanSchedule.For"/> produced.</param>
    /// <param name="worker">Runs one share by index and reports what it read and found.</param>
    /// <param name="maximum">How many hits the merged answer may hold.</param>
    /// <exception cref="ArgumentOutOfRangeException">The cap is not positive.</exception>
    public static (List<THit> Hits, long BytesScanned, int ChunksUnreadable) Across<THit>(
        ScanShare[] shares,
        Func<int, ScanRunPart<THit>> worker,
        int maximum)
        where THit : IComparable<THit>
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);

        var parts = new ScanRunPart<THit>[shares.Length];

        if (shares.Length == 1)
        {
            parts[0] = worker(0);
        }
        else
        {
            // Default options rather than a MaxDegreeOfParallelism: the share count *is* the worker count,
            // so `Parallel.For` over one index per share cannot start more of them than were asked for.
            Parallel.For(0, shares.Length, index => parts[index] = worker(index));
        }

        var scanned = 0L;
        var unreadable = 0;

        foreach (var part in parts)
        {
            scanned += part.BytesScanned;
            unreadable += part.ChunksUnreadable;
        }

        return (
            ScanMerge.Ordered(parts.Select(part => (IReadOnlyList<THit>)part.Hits), maximum),
            scanned,
            unreadable);
    }

    /// <summary>Whether a search's budget is smaller than the memory it was asked to look at.</summary>
    /// <param name="regionLengths">Each region's length, in the order the schedule divided them.</param>
    /// <param name="maximumBytes">The budget the caller set.</param>
    /// <remarks>
    /// From the region list, not the bytes read: a worker that hit its cap early still tells whether the budget covered
    /// everything.
    /// </remarks>
    public static bool StoppedAtBudget(IReadOnlyList<long> regionLengths, long maximumBytes)
    {
        var total = 0L;

        foreach (var length in regionLengths)
        {
            total += length;
        }

        return total > maximumBytes;
    }
}
