namespace Meadowlark.Foundation.Processes;

/// <summary>Represents an immutable set of address ranges known to be readable, kept sorted and merged.</summary>
/// <remarks>Being immutable, an instance can be shared between threads without a lock.</remarks>
public sealed record ReadableRanges
{
    /// <summary>Gets an instance that holds no ranges.</summary>
    public static ReadableRanges None { get; } = new([], []);

    private readonly ulong[] _starts;
    private readonly ulong[] _ends;

    private ReadableRanges(ulong[] starts, ulong[] ends)
    {
        _starts = starts;
        _ends = ends;
    }

    /// <summary>Gets the number of disjoint ranges.</summary>
    public int Count => _starts.Length;

    /// <summary>Determines whether one range contains every byte of <c>[start, end)</c>.</summary>
    /// <param name="start">The first address to check.</param>
    /// <param name="end">The address one past the last to check.</param>
    /// <returns><see langword="true"/> if one range contains every byte; otherwise, <see langword="false"/>.</returns>
    public bool Covers(ulong start, ulong end)
    {
        var index = LastStartAtOrBefore(start);

        return index >= 0 && end <= _ends[index];
    }

    /// <summary>Adds the range <c>[start, end)</c>, merging it with any range it overlaps or touches.</summary>
    /// <param name="start">The first address of the range.</param>
    /// <param name="end">The address one past the last of the range.</param>
    /// <returns>A new instance that holds these ranges and the added one.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="end"/> is not greater than <paramref name="start"/>.</exception>
    public ReadableRanges With(ulong start, ulong end)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(end, start);

        // The first range that ends at or after start can merge; every range that starts at or before end does.
        var first = 0;

        while (first < _starts.Length && _ends[first] < start)
        {
            first++;
        }

        var last = first;
        var mergedStart = start;
        var mergedEnd = end;

        while (last < _starts.Length && _starts[last] <= end)
        {
            mergedStart = Math.Min(mergedStart, _starts[last]);
            mergedEnd = Math.Max(mergedEnd, _ends[last]);
            last++;
        }

        var count = _starts.Length - (last - first) + 1;
        var starts = new ulong[count];
        var ends = new ulong[count];

        Array.Copy(_starts, starts, first);
        Array.Copy(_ends, ends, first);
        starts[first] = mergedStart;
        ends[first] = mergedEnd;
        Array.Copy(_starts, last, starts, first + 1, _starts.Length - last);
        Array.Copy(_ends, last, ends, first + 1, _ends.Length - last);

        return new(starts, ends);
    }

    /// <inheritdoc />
    public bool Equals(ReadableRanges? other) =>
        other is not null && _starts.AsSpan().SequenceEqual(other._starts) && _ends.AsSpan().SequenceEqual(other._ends);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Count, Count == 0 ? 0 : _starts[0], Count == 0 ? 0 : _ends[^1]);

    private int LastStartAtOrBefore(ulong address)
    {
        var index = Array.BinarySearch(_starts, address);

        return index >= 0 ? index : ~index - 1;
    }
}
