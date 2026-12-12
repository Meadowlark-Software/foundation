namespace Meadowlark.Foundation.Processes;

/// <summary>One region of the target's address space, described in platform-neutral terms.</summary>
/// <param name="BaseAddress">Where the region starts.</param>
/// <param name="Size">How long it is.</param>
/// <param name="IsReadable">Whether the platform says the region can be read at all.</param>
/// <param name="Origin">What the region is part of.</param>
/// <remarks>
/// <see cref="IsReadable"/> is the platform's verdict, stored because a portable type cannot compute it. <c>Query</c>
/// answers for unreadable regions too, so "not readable" differs from "no such region".
/// </remarks>
public readonly record struct MemoryRegion(
    nint BaseAddress,
    nuint Size,
    bool IsReadable,
    MemoryOrigin Origin)
{
    /// <summary>Whether the region is one of the kinds <paramref name="scope"/> asks for.</summary>
    /// <param name="scope">Which kinds of region a search walks.</param>
    /// <remarks>
    /// The one switch between <see cref="MemoryOrigin"/> and <see cref="MemoryScope"/>, kept with the record
    /// so it is testable without a process.
    /// </remarks>
    public bool Matches(MemoryScope scope) => Origin switch
    {
        MemoryOrigin.Private => scope.HasFlag(MemoryScope.Private),
        MemoryOrigin.Mapped => scope.HasFlag(MemoryScope.Mapped),
        MemoryOrigin.Image => scope.HasFlag(MemoryScope.Image),
        _ => false,
    };

    /// <summary>
    /// What the address is part of, in words a hypothesis can be judged against.
    /// </summary>
    /// <remarks>Built from <see cref="MemoryOrigin"/>, so it reads the same whatever produced the reading.</remarks>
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
