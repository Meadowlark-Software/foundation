namespace Meadowlark.Foundation.Processes;

/// <summary>Where a pointer to one of a set of values was found, and which value it was.</summary>
/// <param name="Where">The address holding the pointer.</param>
/// <param name="Target">The value it holds, which is one of the values searched for.</param>
public sealed record PointerHit(nint Where, nint Target) : IComparable<PointerHit>
{
    /// <summary>Orders by address, which is the order a merged scan reports in.</summary>
    public int CompareTo(PointerHit? other) => other is null ? 1 : Where.CompareTo(other.Where);

    /// <summary>Whether <paramref name="left"/> orders before <paramref name="right"/>.</summary>
    public static bool operator <(PointerHit? left, PointerHit? right) => Compare(left, right) < 0;

    /// <summary>Whether <paramref name="left"/> orders before or with <paramref name="right"/>.</summary>
    public static bool operator <=(PointerHit? left, PointerHit? right) => Compare(left, right) <= 0;

    /// <summary>Whether <paramref name="left"/> orders after <paramref name="right"/>.</summary>
    public static bool operator >(PointerHit? left, PointerHit? right) => Compare(left, right) > 0;

    /// <summary>Whether <paramref name="left"/> orders after or with <paramref name="right"/>.</summary>
    public static bool operator >=(PointerHit? left, PointerHit? right) => Compare(left, right) >= 0;

    private static int Compare(PointerHit? left, PointerHit? right) =>
        left is null ? (right is null ? 0 : -right.CompareTo(left)) : left.CompareTo(right);
}
