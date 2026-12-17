namespace Meadowlark.Foundation.Processes;

/// <summary>Represents a loaded module's image, which addresses can be named relative to, such as <c>target.exe+0x1A2B3C</c>.</summary>
/// <param name="Module">The module's file name, such as <c>target.exe</c>.</param>
/// <param name="BaseAddress">The address where the image is loaded.</param>
/// <param name="Size">The image's mapped size, as the loader reports it.</param>
public sealed record ModuleImage(string Module, nint BaseAddress, long Size)
{
    /// <summary>Gets the address one past the image's last byte.</summary>
    public long End => BaseAddress + Size;

    /// <summary>Determines whether an address is inside the image.</summary>
    /// <param name="address">The address to check.</param>
    /// <returns><see langword="true"/> if <paramref name="address"/> is inside the image; otherwise, <see langword="false"/>.</returns>
    public bool Contains(nint address) => address >= BaseAddress && address < End;

    /// <summary>Gets the offset of an address from the image's base address.</summary>
    /// <param name="address">The address.</param>
    /// <returns>The offset, or <see langword="null"/> if <paramref name="address"/> is outside the image.</returns>
    public long? RvaOf(nint address) => Contains(address) ? (long)address - BaseAddress : null;

    /// <summary>Describes an address, relative to the module if it is inside the image.</summary>
    /// <param name="address">The address to describe.</param>
    /// <returns>The address as <c>module+0xOFFSET</c>, or as an absolute address if it is outside the image.</returns>
    public string Describe(nint address) =>
        RvaOf(address) is { } rva
            ? FormattableString.Invariant($"{Module}+0x{rva:X}")
            : FormattableString.Invariant($"0x{(long)address:X} (outside {Module})");

    /// <inheritdoc/>
    public override string ToString() =>
        FormattableString.Invariant($"{Module} at 0x{(long)BaseAddress:X}, {Size} bytes");
}
