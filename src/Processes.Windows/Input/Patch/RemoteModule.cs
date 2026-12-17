namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Represents a module loaded in a target process.</summary>
/// <remarks><see cref="BaseAddress"/> is valid only in the target process.</remarks>
public sealed record RemoteModule
{
    /// <summary>Gets the module's file name, such as <c>user32.dll</c>, as the target's module list spells it.</summary>
    public required string FileName { get; init; }

    /// <summary>Gets the address the module is loaded at in the target process.</summary>
    public required nint BaseAddress { get; init; }

    /// <summary>Gets the size of the mapped image, in bytes.</summary>
    public required int ImageSize { get; init; }

    /// <summary>Converts a relative virtual address in this module to an address in the target process.</summary>
    /// <param name="rva">The relative virtual address to convert.</param>
    /// <returns>The address in the target process.</returns>
    public nint AddressOf(uint rva) => BaseAddress + (nint)rva;
}
