using System.Buffers.Binary;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>
/// The header walk both PE readers need, and the bounds-checked field reads they make.
/// </summary>
/// <remarks>
/// A truncated image, missing signature or 32-bit magic throws <see cref="PeImageException"/> naming the field and both
/// values. The caller must supply a whole module image.
/// </remarks>
internal sealed class PeImageReader : IPeImageReader
{
    /// <summary>Where the DOS header keeps the offset of the NT headers.</summary>
    private const int DosLfanewOffset = 0x3C;

    /// <summary>The NT signature, <c>"PE\0\0"</c> read as a little-endian word.</summary>
    private const uint NtSignature = 0x0000_4550;

    /// <summary><c>IMAGE_NT_OPTIONAL_HDR64_MAGIC</c>.</summary>
    private const ushort Pe32PlusMagic = 0x20B;

    /// <summary><c>IMAGE_NT_OPTIONAL_HDR32_MAGIC</c>.</summary>
    private const ushort Pe32Magic = 0x10B;

    /// <summary><c>IMAGE_FILE_HEADER</c> is 20 bytes and sits between the signature and the optional header.</summary>
    private const int FileHeaderSize = 20;

    /// <summary>Where <c>DataDirectory</c> starts in a 64-bit optional header.</summary>
    private const int DataDirectoriesOffset64 = 112;

    /// <summary>One <c>IMAGE_SECTION_HEADER</c> is 40 bytes.</summary>
    public const int SectionHeaderSize = 40;

    /// <inheritdoc />
    public PeImageHeaders ReadHeaders(ReadOnlySpan<byte> image)
    {
        var nt = Slice(image, ReadUInt32(image, DosLfanewOffset, "the DOS header's e_lfanew"), 4 + FileHeaderSize,
            "the NT headers");

        var signature = ReadUInt32(image, nt, "the NT signature");

        if (signature != NtSignature)
        {
            throw new PeImageException(
                $"The image does not begin with a PE signature at its own e_lfanew: read 0x{signature:X8} where " +
                $"0x{NtSignature:X8} (\"PE\\0\\0\") was expected. The bytes are not a PE image, or e_lfanew is " +
                "not where this parser thinks it is.");
        }

        var optional = nt + 4 + FileHeaderSize;
        var magic = ReadUInt16(image, optional, "the optional header's magic");

        var directories = magic switch
        {
            Pe32PlusMagic => optional + DataDirectoriesOffset64,
            Pe32Magic => throw new PeImageException(
                "The image is PE32, not PE32+ (magic 0x10B). The stubs are x64 encodings, so a " +
                "32-bit target is refused rather than patched with bytes it cannot execute."),
            _ => throw new PeImageException(
                $"The optional header's magic is 0x{magic:X4}, which is neither PE32 (0x10B) nor PE32+ (0x20B). " +
                "The image cannot be parsed, so no address in it can be trusted."),
        };

        // NumberOfSections and SizeOfOptionalHeader are the last two words of the file header, and the section
        // table follows the optional header — whose length the image declares rather than this parser assuming.
        var sections = ReadUInt16(image, nt + 4 + 2, "the file header's section count");
        var optionalSize = ReadUInt16(image, nt + 4 + 16, "the file header's optional header size");
        var table = optional + optionalSize;

        Slice(image, (ulong)table, sections * SectionHeaderSize, "the section table");

        return new PeImageHeaders(directories, table, sections);
    }

    /// <inheritdoc />
    public int Slice(ReadOnlySpan<byte> image, ulong rva, int size, string what)
    {
        if (rva + (ulong)size > (ulong)image.Length)
        {
            throw new PeImageException(
                $"{what} is at RVA 0x{rva:X}, {size} byte(s) long, which runs past the {image.Length}-byte image " +
                "supplied. Either the image is truncated or an RVA in it is not the one this parser expects.");
        }

        return (int)rva;
    }

    /// <inheritdoc />
    public uint ReadUInt32(ReadOnlySpan<byte> image, int offset, string what)
    {
        Slice(image, (ulong)offset, 4, what);

        return BinaryPrimitives.ReadUInt32LittleEndian(image[offset..]);
    }

    /// <inheritdoc />
    public ushort ReadUInt16(ReadOnlySpan<byte> image, int offset, string what)
    {
        Slice(image, (ulong)offset, 2, what);

        return BinaryPrimitives.ReadUInt16LittleEndian(image[offset..]);
    }
}
