namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a candidate child structure that holds a pointer to its parent.</summary>
/// <param name="Child">The address where the child starts.</param>
/// <param name="BackOffset">The offset from <paramref name="Child"/> of the pointer to the parent.</param>
public sealed record ChildHit(nint Child, int BackOffset) : IComparable<ChildHit>
{
    /// <summary>Compares this hit with another by <see cref="Child"/>, the order a merged scan reports in.</summary>
    /// <param name="other">The hit to compare with this instance.</param>
    /// <returns>
    /// A negative number, zero, or a positive number as this hit precedes, equals, or follows <paramref name="other"/>; a
    /// <see langword="null"/> <paramref name="other"/> precedes every hit.
    /// </returns>
    public int CompareTo(ChildHit? other) => other is null ? 1 : Child.CompareTo(other.Child);

    /// <summary>Determines whether one hit precedes another.</summary>
    /// <param name="left">The first hit to compare.</param>
    /// <param name="right">The second hit to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> precedes <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator <(ChildHit? left, ChildHit? right) => Compare(left, right) < 0;

    /// <summary>Determines whether one hit precedes or equals another.</summary>
    /// <param name="left">The first hit to compare.</param>
    /// <param name="right">The second hit to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> precedes or equals <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator <=(ChildHit? left, ChildHit? right) => Compare(left, right) <= 0;

    /// <summary>Determines whether one hit follows another.</summary>
    /// <param name="left">The first hit to compare.</param>
    /// <param name="right">The second hit to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> follows <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator >(ChildHit? left, ChildHit? right) => Compare(left, right) > 0;

    /// <summary>Determines whether one hit follows or equals another.</summary>
    /// <param name="left">The first hit to compare.</param>
    /// <param name="right">The second hit to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> follows or equals <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator >=(ChildHit? left, ChildHit? right) => Compare(left, right) >= 0;

    private static int Compare(ChildHit? left, ChildHit? right) =>
        left is null ? (right is null ? 0 : -right.CompareTo(left)) : left.CompareTo(right);
}
