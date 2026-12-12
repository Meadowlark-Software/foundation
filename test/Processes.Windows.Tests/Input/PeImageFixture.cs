using System.Buffers.Binary;
using System.Text;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>A minimal PE32+ image, so both readers can be driven from a fixture rather than from a system DLL.</summary>
/// <remarks>One builder because both readers need an image whose headers, section table and export table agree.</remarks>
internal static class PeImageFixture
{
    /// <summary>The whole image, in bytes. Large enough that the data section is inside the buffer.</summary>
    public const int ImageSize = 0x2000;

    /// <summary>Where the export directory sits, and the tables and strings it points at.</summary>
    public const uint ExportDirectoryRva = 0x200;
    public const int FunctionsTableRva = 0x230;
    public const int NamesTableRva = 0x234;
    public const int OrdinalsTableRva = 0x238;
    public const int NameRva = 0x240;
    public const int ForwarderRva = 0x280;

    /// <summary>An RVA inside the code section, for an export that is real code rather than a forwarder.</summary>
    public const uint FunctionRva = 0x400;

    /// <summary>The executable section, and the non-executable one the check must refuse.</summary>
    public const uint CodeRva = 0x100;
    public const uint CodeSize = 0xF00;
    public const uint DataRva = 0x1000;
    public const uint DataSize = 0x400;

    /// <summary>An RVA inside the data section, which no patch may be aimed at.</summary>
    public const uint AddressInData = DataRva + 0x40;

    /// <summary><c>IMAGE_SCN_CNT_CODE | IMAGE_SCN_MEM_EXECUTE</c>.</summary>
    private const uint CodeCharacteristics = 0x00000020 | 0x20000000;

    /// <summary><c>IMAGE_SCN_CNT_INITIALIZED_DATA | IMAGE_SCN_MEM_READ</c>.</summary>
    private const uint DataCharacteristics = 0x00000040 | 0x40000000;

    /// <summary>The optional header's size, which is where the section table begins.</summary>
    private const int OptionalHeaderSize = 0xF0;

    private const int NumberOfSections = 2;

    /// <summary>Builds an image exporting one name, whose export table may be absent or forwarded.</summary>
    /// <param name="exportName">The single name the export table holds.</param>
    /// <param name="functionRva">What the address table holds for it — code, or an offset into the directory.</param>
    /// <param name="exportSize">The export directory's declared size, which is what decides forwarder-ness.</param>
    /// <param name="forwarder">The forwarder string to place, when the RVA is meant to name one.</param>
    /// <param name="exportTable">Whether to declare an export directory at all.</param>
    public static byte[] Build(
        string exportName = "GetCursorPos",
        uint functionRva = FunctionRva,
        uint exportSize = 0x40,
        string? forwarder = null,
        bool exportTable = true)
    {
        var image = new byte[ImageSize];

        // The DOS header only matters for e_lfanew, which is all either reader takes out of it.
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x3C), 0x80);

        image[0x80] = (byte)'P';
        image[0x81] = (byte)'E';

        var optional = 0x80 + 24;

        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(optional), 0x20B);

        // The file header's section count and optional-header size, which is how the section table is found.
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x80 + 4 + 2), NumberOfSections);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x80 + 4 + 16), OptionalHeaderSize);

        var directories = optional + 112;

        BinaryPrimitives.WriteUInt32LittleEndian(
            image.AsSpan(directories),
            exportTable ? ExportDirectoryRva : 0);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(directories + 4), exportTable ? exportSize : 0);

        WriteSections(image, optional + OptionalHeaderSize);

        if (!exportTable)
        {
            return image;
        }

        var directory = (int)ExportDirectoryRva;

        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(directory + 24), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(directory + 28), FunctionsTableRva);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(directory + 32), NamesTableRva);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(directory + 36), OrdinalsTableRva);

        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(FunctionsTableRva), functionRva);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(NamesTableRva), NameRva);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(OrdinalsTableRva), 0);

        WriteAscii(image, NameRva, exportName);

        if (forwarder is not null)
        {
            WriteAscii(image, ForwarderRva, forwarder);
        }

        return image;
    }

    /// <summary>Writes the two section headers the executable-address check reads.</summary>
    /// <remarks>
    /// <c>IMAGE_SECTION_HEADER</c> is 40 bytes: an 8-byte name, <c>VirtualSize</c> at 8,
    /// <c>VirtualAddress</c> at 12, <c>SizeOfRawData</c> at 16, and <c>Characteristics</c> at 36.
    /// </remarks>
    private static void WriteSections(byte[] image, int table)
    {
        WriteSection(image, table, ".text", CodeRva, CodeSize, CodeCharacteristics);
        WriteSection(image, table + 40, ".data", DataRva, DataSize, DataCharacteristics);
    }

    private static void WriteSection(
        byte[] image,
        int offset,
        string name,
        uint rva,
        uint size,
        uint characteristics)
    {
        WriteAscii(image, offset, name);

        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(offset + 8), size);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(offset + 12), rva);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(offset + 16), size);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(offset + 36), characteristics);
    }

    private static void WriteAscii(byte[] image, int offset, string text)
    {
        Encoding.ASCII.GetBytes(text).CopyTo(image, offset);
        image[offset + text.Length] = 0;
    }
}
