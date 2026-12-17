namespace Meadowlark.Foundation.Processes;

/// <summary>Provides the offset arithmetic of a search for structures that hold a pointer to a parent.</summary>
/// <remarks>
/// A candidate is reported only when its whole span lies inside the bytes read, so a chunk edge cannot invent a structure
/// or report one twice.
/// </remarks>
public static class ChildSearch
{
    /// <summary>Gets every 8-byte-aligned offset, from 0 to <paramref name="span"/>, at which a pointer to the parent could be.</summary>
    /// <param name="span">The number of bytes of each candidate child to search.</param>
    /// <returns>The offsets in ascending order, or an empty list if <paramref name="span"/> is 0.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="span"/> is negative.</exception>
    public static IReadOnlyList<int> Offsets(int span)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(span);

        if (span == 0)
        {
            return [];
        }

        var offsets = new int[(span / sizeof(long)) + 1];

        for (var index = 0; index < offsets.Length; index++)
        {
            offsets[index] = index * sizeof(long);
        }

        return offsets;
    }

    /// <summary>Gets the candidate child starts whose whole span lies inside a buffer.</summary>
    /// <param name="chunkLength">The number of bytes in the buffer.</param>
    /// <param name="matchOffset">The offset in the buffer where the parent's address was found.</param>
    /// <param name="span">The number of bytes of each candidate child to search.</param>
    /// <param name="offsets">The offsets to try, from <see cref="Offsets"/> or already known.</param>
    /// <returns>The offsets in the buffer of the candidate starts, in the order of <paramref name="offsets"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="chunkLength"/>, <paramref name="span"/> or <paramref name="matchOffset"/> is negative, or
    /// <paramref name="matchOffset"/> is not inside the buffer.
    /// </exception>
    public static IEnumerable<int> StartsWithin(
        int chunkLength,
        int matchOffset,
        int span,
        IReadOnlyList<int> offsets)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(chunkLength);
        ArgumentOutOfRangeException.ThrowIfNegative(span);
        ArgumentOutOfRangeException.ThrowIfNegative(matchOffset);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(matchOffset, chunkLength);

        foreach (var offset in offsets)
        {
            if (offset < 0 || offset > matchOffset)
            {
                // The back-pointer would sit before the structure it belongs to, which is not a layout any
                // compiler emits; a match near the start of a chunk otherwise reports exactly that.
                continue;
            }

            var start = matchOffset - offset;

            if ((long)start + span > chunkLength)
            {
                continue;
            }

            yield return start;
        }
    }
}
