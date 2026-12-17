namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Defines methods that read a PE image's headers and fields, with bounds checks.</summary>
internal interface IPeImageReader
{
    /// <summary>Reads the locations of the data directories and section table.</summary>
    /// <param name="image">The module's bytes, indexed by relative virtual address.</param>
    /// <exception cref="PeImageException">The image is truncated, not PE, or not PE32+.</exception>
    PeImageHeaders ReadHeaders(ReadOnlySpan<byte> image);

    /// <summary>Checks that a range is inside the image and returns its offset.</summary>
    /// <exception cref="PeImageException">The range runs past the image.</exception>
    int Slice(ReadOnlySpan<byte> image, ulong rva, int size, string what);

    /// <summary>Reads a little-endian 32-bit field.</summary>
    /// <exception cref="PeImageException">The field runs past the image.</exception>
    uint ReadUInt32(ReadOnlySpan<byte> image, int offset, string what);

    /// <summary>Reads a little-endian 16-bit field.</summary>
    /// <exception cref="PeImageException">The field runs past the image.</exception>
    ushort ReadUInt16(ReadOnlySpan<byte> image, int offset, string what);
}
