namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>
/// A region as this platform reports it, with the platform's own words kept where only this platform reads
/// them.
/// </summary>
/// <remarks>
/// A refusal must quote the actual <c>MEM_*</c> state and <c>PAGE_*</c> protection, which
/// <see cref="MemoryRegion"/> does not carry.
/// </remarks>
internal readonly record struct WindowsPlatformRegion(nint BaseAddress, nuint Size, uint State, uint Protect, uint Type)
{
    /// <summary>Whether the platform says the region can be read at all.</summary>
    /// <remarks>
    /// Committed, and not protected against access. A guard page is committed and readable exactly once,
    /// which is not something a scan may rely on, so it is refused here with <c>PAGE_NOACCESS</c>.
    /// </remarks>
    public bool IsReadable =>
        State == NativeMethods.MemCommit &&
        (Protect & (NativeMethods.PageNoAccess | NativeMethods.PageGuard)) == 0;

    /// <summary>What the region is part of, in the portable vocabulary.</summary>
    /// <remarks>
    /// The one mapping from this platform's type word to <see cref="MemoryOrigin"/>. A word that is none of
    /// the three is <see cref="MemoryOrigin.Unknown"/> rather than a guess: <c>MEM_FREE</c> is zero, and a
    /// free region classified as a heap would send a search walking addresses that are not there.
    /// </remarks>
    public MemoryOrigin Origin => Type switch
    {
        NativeMethods.MemPrivate => MemoryOrigin.Private,
        NativeMethods.MemMapped => MemoryOrigin.Mapped,
        NativeMethods.MemImage => MemoryOrigin.Image,
        _ => MemoryOrigin.Unknown,
    };

    /// <summary>The portable description the reader hands out.</summary>
    public MemoryRegion ToPortable() => new(
        BaseAddress: BaseAddress,
        Size: Size,
        IsReadable: IsReadable,
        Origin: Origin);

    /// <summary>This platform's own words about the region, for a message a person reads.</summary>
    public string Describe() =>
        FormattableString.Invariant($"state 0x{State:X} protect 0x{Protect:X}");
}
