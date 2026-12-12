namespace Meadowlark.Foundation.Processes;

/// <summary>
/// Puts the hits from several workers into one answer: address order, and capped.
/// </summary>
/// <remarks>
/// Sorted into address order and capped after the merge, so the answer does not depend on which worker finished first.
/// </remarks>
public static class ScanMerge
{
    /// <summary>
    /// Merges the per-worker hit lists into one ascending list, keeping at most
    /// <paramref name="maximum"/> of them.
    /// </summary>
    /// <param name="parts">Each worker's hits, already ascending within itself.</param>
    /// <param name="maximum">How many hits the answer may hold.</param>
    /// <exception cref="ArgumentOutOfRangeException">The cap is not positive.</exception>
    public static List<TOffset> Ordered<TOffset>(IEnumerable<IReadOnlyList<TOffset>> parts, int maximum)
        where TOffset : IComparable<TOffset>
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);

        var total = 0;

        foreach (var part in parts)
        {
            total += part.Count;
        }

        // Copy every part before trimming: taking hits as they arrive would make the answer depend on worker order.
        var merged = new List<TOffset>(total);

        foreach (var part in parts)
        {
            for (var index = 0; index < part.Count; index++)
            {
                merged.Add(part[index]);
            }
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
