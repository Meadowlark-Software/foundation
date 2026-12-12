namespace Meadowlark.Foundation.Processes;

/// <summary>
/// The image an address is relative to: which module, where it is loaded, and how big it is.
/// </summary>
/// <remarks>
/// Lets a failure name <c>target.exe+0x1A2B3C</c> rather than a per-launch absolute address.
/// </remarks>
/// <param name="Module">The module's file name, e.g. <c>target.exe</c>.</param>
/// <param name="BaseAddress">Where the image is loaded in this process.</param>
/// <param name="Size">The image's mapped size, as the loader reports it.</param>
public sealed record ModuleImage(string Module, nint BaseAddress, long Size)
{
    /// <summary>One past the last mapped byte.</summary>
    public long End => BaseAddress + Size;

    /// <summary>Whether an address is inside the image.</summary>
    public bool Contains(nint address) => address >= BaseAddress && address < End;

    /// <summary>The offset of an address from the image base, or <c>null</c> when it is outside.</summary>
    /// <remarks>
    /// Nullable rather than a signed difference, because an address below the image base would
    /// otherwise report a negative "offset" that reads like a plausible small number.
    /// </remarks>
    public long? RvaOf(nint address) => Contains(address) ? (long)address - BaseAddress : null;

    /// <summary>An address named the way a person can act on: module-relative when it is inside.</summary>
    public string Describe(nint address) =>
        RvaOf(address) is { } rva
            ? FormattableString.Invariant($"{Module}+0x{rva:X}")
            : FormattableString.Invariant($"0x{(long)address:X} (outside {Module})");

    /// <inheritdoc/>
    public override string ToString() =>
        FormattableString.Invariant($"{Module} at 0x{(long)BaseAddress:X}, {Size} bytes");
}
