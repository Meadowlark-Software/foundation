namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a pointer found by a pointer search.</summary>
/// <param name="Where">The address of the pointer.</param>
/// <param name="Target">The pointer's value, one of the values searched for.</param>
public sealed record PointerHit(nint Where, nint Target) : IComparable<PointerHit>
{
    /// <summary>Compares this hit with another by <see cref="Where"/>, the order a merged scan reports in.</summary>
    /// <param name="other">The hit to compare with this instance.</param>
    /// <returns>
    /// A negative number, zero, or a positive number as this hit precedes, equals, or follows <paramref name="other"/>; a
    /// <see langword="null"/> <paramref name="other"/> precedes every hit.
    /// </returns>
    public int CompareTo(PointerHit? other) => other is null ? 1 : Where.CompareTo(other.Where);

    /// <summary>Determines whether one hit precedes another.</summary>
    /// <param name="left">The first hit to compare.</param>
    /// <param name="right">The second hit to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> precedes <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator <(PointerHit? left, PointerHit? right) => Compare(left, right) < 0;

    /// <summary>Determines whether one hit precedes or equals another.</summary>
    /// <param name="left">The first hit to compare.</param>
    /// <param name="right">The second hit to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> precedes or equals <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator <=(PointerHit? left, PointerHit? right) => Compare(left, right) <= 0;

    /// <summary>Determines whether one hit follows another.</summary>
    /// <param name="left">The first hit to compare.</param>
    /// <param name="right">The second hit to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> follows <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator >(PointerHit? left, PointerHit? right) => Compare(left, right) > 0;

    /// <summary>Determines whether one hit follows or equals another.</summary>
    /// <param name="left">The first hit to compare.</param>
    /// <param name="right">The second hit to compare.</param>
    /// <returns><see langword="true"/> if <paramref name="left"/> follows or equals <paramref name="right"/>; otherwise, <see langword="false"/>.</returns>
    public static bool operator >=(PointerHit? left, PointerHit? right) => Compare(left, right) >= 0;

    private static int Compare(PointerHit? left, PointerHit? right) =>
        left is null ? (right is null ? 0 : -right.CompareTo(left)) : left.CompareTo(right);
}
