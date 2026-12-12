namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>One module loaded in the target process, as the target's own module list reports it.</summary>
/// <remarks>
/// The base address is valid only in the target: ASLR gives each process its own. <see cref="ImageSize"/> is the mapped
/// size, which bounds header and export reads.
/// </remarks>
public sealed record RemoteModule
{
    /// <summary>The module's file name, such as <c>user32.dll</c>, as the target's module list spells it.</summary>
    public required string FileName { get; init; }

    /// <summary>The address the module is loaded at, in the target process.</summary>
    public required nint BaseAddress { get; init; }

    /// <summary>The mapped image's size in bytes.</summary>
    public required int ImageSize { get; init; }

    /// <summary>Adds a module-relative RVA to this module's base, in the target's address space.</summary>
    public nint AddressOf(uint rva) => BaseAddress + (nint)rva;
}
