namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>Represents a memory region as Windows reports it, with its <c>MEM_*</c> state and <c>PAGE_*</c> protection.</summary>
/// <remarks>An exception message quotes the state and protection, which <see cref="MemoryRegion"/> does not carry.</remarks>
internal readonly record struct WindowsPlatformRegion(nint BaseAddress, nuint Size, uint State, uint Protect, uint Type)
{
    /// <summary>Gets a value indicating whether the region is committed and readable.</summary>
    /// <remarks>A guard page is readable only once, so it is treated as unreadable, like <c>PAGE_NOACCESS</c>.</remarks>
    public bool IsReadable =>
        State == NativeMethods.MemCommit &&
        (Protect & (NativeMethods.PageNoAccess | NativeMethods.PageGuard)) == 0;

    /// <summary>Gets the region's origin.</summary>
    /// <remarks>A type that is not private, mapped, or image, such as <c>MEM_FREE</c>, is <see cref="MemoryOrigin.Unknown"/>.</remarks>
    public MemoryOrigin Origin => Type switch
    {
        NativeMethods.MemPrivate => MemoryOrigin.Private,
        NativeMethods.MemMapped => MemoryOrigin.Mapped,
        NativeMethods.MemImage => MemoryOrigin.Image,
        _ => MemoryOrigin.Unknown,
    };

    /// <summary>Converts the region to the platform-independent <see cref="MemoryRegion"/>.</summary>
    public MemoryRegion ToPortable() => new(
        BaseAddress: BaseAddress,
        Size: Size,
        IsReadable: IsReadable,
        Origin: Origin);

    /// <summary>Describes the region's state, protection, and type, for a message.</summary>
    public string Describe() =>
        FormattableString.Invariant($"state 0x{State:X} protect 0x{Protect:X}");
}
