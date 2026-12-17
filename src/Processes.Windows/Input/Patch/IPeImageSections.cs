namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Defines methods that inspect the sections of a PE image.</summary>
public interface IPeImageSections
{
    /// <summary>Determines whether a relative virtual address is in an executable section.</summary>
    /// <param name="image">The module's bytes, indexed by relative virtual address.</param>
    /// <param name="rva">The relative virtual address to check.</param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="rva"/> is in a section marked executable; otherwise, <see langword="false"/>.
    /// </returns>
    bool ContainsExecutableCode(ReadOnlySpan<byte> image, uint rva);

    /// <summary>Describes the section that contains a relative virtual address.</summary>
    /// <param name="image">The module's bytes, indexed by relative virtual address.</param>
    /// <param name="rva">The relative virtual address to describe.</param>
    /// <returns>A description of the section, for an error message.</returns>
    string Describe(ReadOnlySpan<byte> image, uint rva);
}
