namespace Meadowlark.Foundation.Processes;

/// <summary>Provides a method that merges the hits of several search workers.</summary>
public static class ScanMerge
{
    /// <summary>Merges the workers' hits into one ascending list of at most <paramref name="maximum"/> hits.</summary>
    /// <typeparam name="TOffset">The type of hit.</typeparam>
    /// <param name="parts">Each worker's hits, in ascending order.</param>
    /// <param name="maximum">The largest number of hits to return.</param>
    /// <returns>The lowest <paramref name="maximum"/> hits, in ascending order.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is not positive.</exception>
    /// <remarks>The hits are sorted before they are limited, so the result does not depend on the order the workers finished in.</remarks>
    public static List<TOffset> Ordered<TOffset>(IEnumerable<IReadOnlyList<TOffset>> parts, int maximum)
        where TOffset : IComparable<TOffset>
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);

        // Copy every part before trimming: taking hits as they arrive would make the answer depend on worker order.
        var merged = new List<TOffset>();

        foreach (var part in parts)
        {
            merged.AddRange(part);
        }

        // Sorting a list of hits is cheap beside the read that produced it — a scan yields tens of hits,
        // not millions — and it is the only step that makes the answer independent of thread scheduling.
        merged.Sort();

        if (merged.Count > maximum)
        {
            merged.RemoveRange(maximum, merged.Count - maximum);
        }

        return merged;
    }
}
