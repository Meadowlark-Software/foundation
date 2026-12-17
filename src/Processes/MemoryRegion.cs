namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a region of a process's address space.</summary>
/// <param name="BaseAddress">The address where the region starts.</param>
/// <param name="Size">The number of bytes in the region.</param>
/// <param name="IsReadable">A value indicating whether the platform reports the region as readable.</param>
/// <param name="Origin">What the region is part of.</param>
/// <remarks>
/// <see cref="IMemoryReader.Query"/> returns unreadable regions too, so "not readable" differs from "no such region".
/// </remarks>
public readonly record struct MemoryRegion(
    nint BaseAddress,
    nuint Size,
    bool IsReadable,
    MemoryOrigin Origin)
{
    /// <summary>Determines whether the region is one of the kinds a scope includes.</summary>
    /// <param name="scope">The kinds of region to include.</param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="scope"/> includes the region's <see cref="Origin"/>; otherwise,
    /// <see langword="false"/>. A region of <see cref="MemoryOrigin.Unknown"/> origin matches no scope.
    /// </returns>
    public bool Matches(MemoryScope scope) => Origin switch
    {
        MemoryOrigin.Private => scope.HasFlag(MemoryScope.Private),
        MemoryOrigin.Mapped => scope.HasFlag(MemoryScope.Mapped),
        MemoryOrigin.Image => scope.HasFlag(MemoryScope.Image),
        _ => false,
    };

    /// <summary>Gets a description of what the region is part of, such as "a private allocation", from its <see cref="Origin"/>.</summary>
    public string Kind => Origin switch
    {
        MemoryOrigin.Image => "a module's own pages",
        MemoryOrigin.Mapped => "a file mapping",
        MemoryOrigin.Private => "a private allocation",
        _ => "a region of no kind this reader knows",
    };

    /// <inheritdoc/>
    public override string ToString() =>
        FormattableString.Invariant(
            $"0x{(long)BaseAddress:X} size 0x{Size:X} {(IsReadable ? "readable" : "unreadable")}, {Kind}");
}
