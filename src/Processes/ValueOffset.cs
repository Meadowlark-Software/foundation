namespace Meadowlark.Foundation.Processes;

/// <summary>Where a <c>long</c>-sized value was found, and what it was.</summary>
/// <param name="Offset">How far into the region the value sits.</param>
/// <param name="Value">The value itself, one of the set that was searched for.</param>
public readonly record struct ValueOffset(long Offset, long Value) : IComparable<ValueOffset>
{
    /// <summary>Orders by offset, which is the order a merged scan reports in.</summary>
    public int CompareTo(ValueOffset other) => Offset.CompareTo(other.Offset);

    /// <summary>Whether <paramref name="left"/> orders before <paramref name="right"/>.</summary>
    public static bool operator <(ValueOffset left, ValueOffset right) => left.CompareTo(right) < 0;

    /// <summary>Whether <paramref name="left"/> orders before or with <paramref name="right"/>.</summary>
    public static bool operator <=(ValueOffset left, ValueOffset right) => left.CompareTo(right) <= 0;

    /// <summary>Whether <paramref name="left"/> orders after <paramref name="right"/>.</summary>
    public static bool operator >(ValueOffset left, ValueOffset right) => left.CompareTo(right) > 0;

    /// <summary>Whether <paramref name="left"/> orders after or with <paramref name="right"/>.</summary>
    public static bool operator >=(ValueOffset left, ValueOffset right) => left.CompareTo(right) >= 0;
}
