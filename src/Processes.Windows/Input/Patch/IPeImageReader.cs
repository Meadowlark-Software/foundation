namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Reads a PE image's headers and fields, refusing any read that runs off the image.</summary>
internal interface IPeImageReader
{
    /// <summary>Finds the data directories and section table, or refuses the image by name.</summary>
    /// <param name="image">The module's bytes, addressed by their own RVAs.</param>
    /// <exception cref="PeImageException">The image is truncated, not PE, or not PE32+.</exception>
    PeImageHeaders ReadHeaders(ReadOnlySpan<byte> image);

    /// <summary>Bounds-checks an RVA and its length against the image, returning the offset to read from.</summary>
    /// <exception cref="PeImageException">The range runs past the image.</exception>
    int Slice(ReadOnlySpan<byte> image, ulong rva, int size, string what);

    /// <summary>Reads a little-endian 32-bit field, refusing an offset that runs off the image.</summary>
    /// <exception cref="PeImageException">The field runs past the image.</exception>
    uint ReadUInt32(ReadOnlySpan<byte> image, int offset, string what);

    /// <summary>Reads a little-endian 16-bit field, refusing an offset that runs off the image.</summary>
    /// <exception cref="PeImageException">The field runs past the image.</exception>
    ushort ReadUInt16(ReadOnlySpan<byte> image, int offset, string what);
}
