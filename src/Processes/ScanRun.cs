namespace Meadowlark.Foundation.Processes;

/// <summary>Provides methods that run a search's workers and merge their results.</summary>
public static class ScanRun
{
    /// <summary>Runs one worker per share, concurrently if there is more than one, and merges their hits in address order.</summary>
    /// <typeparam name="THit">The type of hit.</typeparam>
    /// <param name="shares">The shares <see cref="ScanSchedule.For"/> returned.</param>
    /// <param name="worker">The method that runs the share at an index and returns what it read and found.</param>
    /// <param name="maximum">The largest number of hits to return.</param>
    /// <returns>The merged hits, the number of bytes scanned, and the number of unreadable chunks.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is not positive.</exception>
    /// <remarks>A single share runs on the calling thread.</remarks>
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

    /// <summary>Determines whether a search's byte budget is smaller than the regions it was asked to search.</summary>
    /// <param name="regionLengths">The length of each region.</param>
    /// <param name="maximumBytes">The search's byte budget.</param>
    /// <returns>
    /// <see langword="true"/> if the regions hold more than <paramref name="maximumBytes"/> bytes; otherwise,
    /// <see langword="false"/>.
    /// </returns>
    /// <remarks>The result depends on the regions, not the bytes read, so a search that stopped early at its hit limit still reports it correctly.</remarks>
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
