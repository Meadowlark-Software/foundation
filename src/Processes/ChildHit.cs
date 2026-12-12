namespace Meadowlark.Foundation.Processes;

/// <summary>A structure that refers to a parent, and the offset at which it carries that reference.</summary>
/// <param name="Child">Where the candidate child structure starts.</param>
/// <param name="BackOffset">The offset from <paramref name="Child"/> whose pointer is the parent.</param>
public sealed record ChildHit(nint Child, int BackOffset) : IComparable<ChildHit>
{
    /// <summary>Orders by address, which is the order a merged scan reports in.</summary>
    public int CompareTo(ChildHit? other) => other is null ? 1 : Child.CompareTo(other.Child);

    /// <summary>Whether <paramref name="left"/> orders before <paramref name="right"/>.</summary>
    public static bool operator <(ChildHit? left, ChildHit? right) => Compare(left, right) < 0;

    /// <summary>Whether <paramref name="left"/> orders before or with <paramref name="right"/>.</summary>
    public static bool operator <=(ChildHit? left, ChildHit? right) => Compare(left, right) <= 0;

    /// <summary>Whether <paramref name="left"/> orders after <paramref name="right"/>.</summary>
    public static bool operator >(ChildHit? left, ChildHit? right) => Compare(left, right) > 0;

    /// <summary>Whether <paramref name="left"/> orders after or with <paramref name="right"/>.</summary>
    public static bool operator >=(ChildHit? left, ChildHit? right) => Compare(left, right) >= 0;

    private static int Compare(ChildHit? left, ChildHit? right) =>
        left is null ? (right is null ? 0 : -right.CompareTo(left)) : left.CompareTo(right);
}
