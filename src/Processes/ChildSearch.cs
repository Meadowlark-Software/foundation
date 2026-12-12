namespace Meadowlark.Foundation.Processes;

/// <summary>
/// The arithmetic of a search for structures that hold a parent's address in a field.
/// </summary>
/// <remarks>
/// A candidate is reported only when its whole span lies inside the bytes in hand, so a chunk edge cannot invent a
/// structure or report one twice.
/// </remarks>
public static class ChildSearch
{
    /// <summary>Every aligned offset a back-pointer could sit at, given how far into each child to look.</summary>
    /// <param name="span">How many bytes of a candidate child are searched.</param>
    /// <remarks>
    /// Eight-byte aligned, matching the structures followed. The span's end is included, so a back-pointer in the last
    /// qword is found.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The span is negative.</exception>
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

    /// <summary>
    /// The candidate starts a buffer of <paramref name="chunkLength"/> bytes can vouch for.
    /// </summary>
    /// <remarks>Starts whose span is not wholly in the buffer are skipped. Order follows <paramref name="offsets"/>.</remarks>
    /// <param name="chunkLength">How many bytes the buffer holds.</param>
    /// <param name="matchOffset">Where inside it the parent's address was found.</param>
    /// <param name="span">How many bytes of a candidate child are searched.</param>
    /// <param name="offsets">The offsets to try, from <see cref="Offsets"/> or offsets already known.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The chunk length or span is negative, or the match is not inside the chunk.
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
