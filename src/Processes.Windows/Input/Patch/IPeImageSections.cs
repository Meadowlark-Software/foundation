namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Decides whether an RVA falls inside a section the loader marks executable.</summary>
public interface IPeImageSections
{
    /// <summary>Whether <paramref name="rva"/> lands in a section the image marks executable.</summary>
    /// <param name="image">The module's bytes, addressed by their own RVAs.</param>
    /// <param name="rva">The module-relative address to check.</param>
    bool ContainsExecutableCode(ReadOnlySpan<byte> image, uint rva);

    /// <summary>Describes where an RVA falls, for a refusal that names what it found.</summary>
    /// <param name="image">The module's bytes, addressed by their own RVAs.</param>
    /// <param name="rva">The module-relative address to describe.</param>
    string Describe(ReadOnlySpan<byte> image, uint rva);
}
