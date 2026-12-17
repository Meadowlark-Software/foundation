namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Inspects the sections of a PE image.</summary>
/// <remarks>
/// Requiring an executable section catches a miscomputed address before a patch writes to it. A section's extent is the
/// larger of its virtual and raw sizes, because some linkers leave one zero.
/// </remarks>
internal sealed class PeImageSections : IPeImageSections
{
    /// <summary><c>IMAGE_SCN_MEM_EXECUTE</c>: the section's pages are executable.</summary>
    private const uint MemExecute = 0x20000000;

    /// <summary><c>IMAGE_SCN_CNT_CODE</c>: the section contains code.</summary>
    private const uint ContainsCode = 0x00000020;

    private readonly IPeImageReader _pe;

    public PeImageSections(IPeImageReader pe)
    {
        _pe = pe;
    }

    /// <inheritdoc />
    /// <remarks>A section with <c>CNT_CODE</c> or <c>MEM_EXECUTE</c> qualifies; linkers may set either or both.</remarks>
    public bool ContainsExecutableCode(ReadOnlySpan<byte> image, uint rva)
    {
        var headers = _pe.ReadHeaders(image);

        for (var index = 0; index < headers.SectionCount; index++)
        {
            var section = _pe.Slice(
                image,
                (ulong)headers.SectionTable + (ulong)(index * PeImageReader.SectionHeaderSize),
                PeImageReader.SectionHeaderSize,
                "a section header");

            var characteristics = _pe.ReadUInt32(image, section + 36, "a section's characteristics");

            if ((characteristics & (MemExecute | ContainsCode)) == 0)
            {
                continue;
            }

            var virtualSize = _pe.ReadUInt32(image, section + 8, "a section's virtual size");
            var virtualAddress = _pe.ReadUInt32(image, section + 12, "a section's virtual address");
            var rawSize = _pe.ReadUInt32(image, section + 16, "a section's raw size");
            var extent = Math.Max(virtualSize, rawSize);

            if (rva >= virtualAddress && rva < (ulong)virtualAddress + extent)
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    /// <returns>The section's name and characteristics, or that no section contains the address.</returns>
    public string Describe(ReadOnlySpan<byte> image, uint rva)
    {
        var headers = _pe.ReadHeaders(image);

        for (var index = 0; index < headers.SectionCount; index++)
        {
            var section = _pe.Slice(
                image,
                (ulong)headers.SectionTable + (ulong)(index * PeImageReader.SectionHeaderSize),
                PeImageReader.SectionHeaderSize,
                "a section header");

            var virtualSize = _pe.ReadUInt32(image, section + 8, "a section's virtual size");
            var virtualAddress = _pe.ReadUInt32(image, section + 12, "a section's virtual address");
            var rawSize = _pe.ReadUInt32(image, section + 16, "a section's raw size");
            var characteristics = _pe.ReadUInt32(image, section + 36, "a section's characteristics");
            var extent = Math.Max(virtualSize, rawSize);

            if (rva >= virtualAddress && rva < (ulong)virtualAddress + extent)
            {
                var name = image.Slice(section, 8);
                var terminator = name.IndexOf((byte)0);
                var text = System.Text.Encoding.ASCII.GetString(
                    terminator < 0 ? name : name[..terminator]);

                return $"section '{text}' at 0x{virtualAddress:X}+0x{extent:X}, characteristics 0x" +
                    $"{characteristics:X8}";
            }
        }

        return $"no section of the image, whose {headers.SectionCount} section(s) span the module";
    }
}
