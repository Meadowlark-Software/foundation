namespace Meadowlark.Foundation.Processes;

/// <summary>Where a candidate child starts, and the offset at which it carries its parent.</summary>
/// <param name="Start">How far into the region the child starts.</param>
/// <param name="BackOffset">The offset from the child's start whose pointer is the parent.</param>
public readonly record struct ChildOffset(long Start, int BackOffset) : IComparable<ChildOffset>
{
    /// <summary>Orders by start, which is the order a merged scan reports in.</summary>
    public int CompareTo(ChildOffset other) => Start.CompareTo(other.Start);

    /// <summary>Whether <paramref name="left"/> orders before <paramref name="right"/>.</summary>
    public static bool operator <(ChildOffset left, ChildOffset right) => left.CompareTo(right) < 0;

    /// <summary>Whether <paramref name="left"/> orders before or with <paramref name="right"/>.</summary>
    public static bool operator <=(ChildOffset left, ChildOffset right) => left.CompareTo(right) <= 0;

    /// <summary>Whether <paramref name="left"/> orders after <paramref name="right"/>.</summary>
    public static bool operator >(ChildOffset left, ChildOffset right) => left.CompareTo(right) > 0;

    /// <summary>Whether <paramref name="left"/> orders after or with <paramref name="right"/>.</summary>
    public static bool operator >=(ChildOffset left, ChildOffset right) => left.CompareTo(right) >= 0;
}
