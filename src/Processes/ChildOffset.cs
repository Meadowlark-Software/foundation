namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a candidate child structure found in a region, relative to the region's start.</summary>
/// <param name="Start">The offset in the region where the child starts.</param>
/// <param name="BackOffset">The offset from the child's start of the pointer to the parent.</param>
public readonly record struct ChildOffset(long Start, int BackOffset) : IComparable<ChildOffset>
{
    /// <summary>Compares this offset with another by <see cref="Start"/>, the order a merged scan reports in.</summary>
    /// <param name="other">The offset to compare with this instance.</param>
    /// <returns>A negative number, zero, or a positive number as this offset precedes, equals, or follows <paramref name="other"/>.</returns>
    public int CompareTo(ChildOffset other) => Start.CompareTo(other.Start);

    /// <summary>Determines whether one offset precedes another.</summary>
    /// <param name="left">The first offset to compare.</param>
    /// <param name="right">The second offset to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> precedes <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator <(ChildOffset left, ChildOffset right) => left.CompareTo(right) < 0;

    /// <summary>Determines whether one offset precedes or equals another.</summary>
    /// <param name="left">The first offset to compare.</param>
    /// <param name="right">The second offset to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> precedes or equals <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator <=(ChildOffset left, ChildOffset right) => left.CompareTo(right) <= 0;

    /// <summary>Determines whether one offset follows another.</summary>
    /// <param name="left">The first offset to compare.</param>
    /// <param name="right">The second offset to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> follows <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator >(ChildOffset left, ChildOffset right) => left.CompareTo(right) > 0;

    /// <summary>Determines whether one offset follows or equals another.</summary>
    /// <param name="left">The first offset to compare.</param>
    /// <param name="right">The second offset to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> follows or equals <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator >=(ChildOffset left, ChildOffset right) => left.CompareTo(right) >= 0;
}
