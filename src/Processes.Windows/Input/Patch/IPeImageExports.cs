namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Finds an export in a PE image's export directory, from the image's own bytes.</summary>
internal interface IPeImageExports
{
    /// <summary>Finds <paramref name="exportName"/> in <paramref name="image"/>'s export directory.</summary>
    /// <param name="image">The module's bytes, addressed by their own RVAs.</param>
    /// <param name="exportName">The export's name, compared case-sensitively as the format stores it.</param>
    /// <param name="target">What the export names: code in this module, or another module's export.</param>
    /// <returns>Whether the module exports that name at all.</returns>
    bool TryFind(ReadOnlySpan<byte> image, string exportName, out ExportTarget target);
}
