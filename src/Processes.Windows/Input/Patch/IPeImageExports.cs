namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Defines a method that finds an export in a PE image's export directory.</summary>
internal interface IPeImageExports
{
    /// <summary>Finds an export by name in an image's export directory.</summary>
    /// <param name="image">The module's bytes, indexed by relative virtual address.</param>
    /// <param name="exportName">The export's name, compared case-sensitively.</param>
    /// <param name="target">The export's code in this module, or the export it forwards to.</param>
    /// <returns><see langword="true"/> if the module exports <paramref name="exportName"/>; otherwise, <see langword="false"/>.</returns>
    bool TryFind(ReadOnlySpan<byte> image, string exportName, out ExportTarget target);
}
