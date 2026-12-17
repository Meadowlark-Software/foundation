namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a 64-bit value found in a region, relative to the region's start.</summary>
/// <param name="Offset">The offset in the region of the value.</param>
/// <param name="Value">The value, one of those searched for.</param>
public readonly record struct ValueOffset(long Offset, long Value) : IComparable<ValueOffset>
{
    /// <summary>Compares this offset with another by <see cref="Offset"/>, the order a merged scan reports in.</summary>
    /// <param name="other">The offset to compare with this instance.</param>
    /// <returns>A negative number, zero, or a positive number as this offset precedes, equals, or follows <paramref name="other"/>.</returns>
    public int CompareTo(ValueOffset other) => Offset.CompareTo(other.Offset);

    /// <summary>Determines whether one offset precedes another.</summary>
    /// <param name="left">The first offset to compare.</param>
    /// <param name="right">The second offset to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> precedes <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator <(ValueOffset left, ValueOffset right) => left.CompareTo(right) < 0;

    /// <summary>Determines whether one offset precedes or equals another.</summary>
    /// <param name="left">The first offset to compare.</param>
    /// <param name="right">The second offset to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> precedes or equals <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator <=(ValueOffset left, ValueOffset right) => left.CompareTo(right) <= 0;

    /// <summary>Determines whether one offset follows another.</summary>
    /// <param name="left">The first offset to compare.</param>
    /// <param name="right">The second offset to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> follows <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator >(ValueOffset left, ValueOffset right) => left.CompareTo(right) > 0;

    /// <summary>Determines whether one offset follows or equals another.</summary>
    /// <param name="left">The first offset to compare.</param>
    /// <param name="right">The second offset to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> follows or equals <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator >=(ValueOffset left, ValueOffset right) => left.CompareTo(right) >= 0;
}
