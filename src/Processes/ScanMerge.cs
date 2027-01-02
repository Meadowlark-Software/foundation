namespace Meadowlark.Foundation.Processes;

/// <summary>Provides a method that merges the hits of several search workers.</summary>
internal static class ScanMerge
{
    /// <summary>Merges the workers' hits into one ascending list of at most <paramref name="maximum"/> hits.</summary>
    /// <typeparam name="THit">The type of hit.</typeparam>
    /// <param name="parts">Each worker's hits.</param>
    /// <param name="position">The method that gets the address or offset that a hit is ordered by.</param>
    /// <param name="maximum">The largest number of hits to return.</param>
    /// <returns>The lowest <paramref name="maximum"/> hits, in ascending order.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is not positive.</exception>
    /// <remarks>The hits are sorted before they are limited, so the result does not depend on the order the workers finished in.</remarks>
    public static List<THit> Ordered<THit>(IEnumerable<IReadOnlyList<THit>> parts, Func<THit, long> position, int maximum)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);

        return [.. parts.SelectMany(part => part).OrderBy(position).Take(maximum)];
    }
}
