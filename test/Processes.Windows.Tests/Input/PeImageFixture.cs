using System.Buffers.Binary;
using System.Text;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Provides a minimal PE32+ image, so that tests do not depend on a system DLL.</summary>
internal static class PeImageFixture
{
    /// <summary>The size of the image, in bytes, which is large enough to contain the data section.</summary>
    public const int ImageSize = 0x2000;

    /// <summary>The locations of the export directory and of the tables and strings it refers to.</summary>
    public const uint ExportDirectoryRva = 0x200;
    public const int FunctionsTableRva = 0x230;
    public const int NamesTableRva = 0x234;
    public const int OrdinalsTableRva = 0x238;
    public const int NameRva = 0x240;
    public const int ForwarderRva = 0x280;

    /// <summary>An RVA in the code section, for an export that is not a forwarder.</summary>
    public const uint FunctionRva = 0x400;

    /// <summary>The locations and sizes of the executable section and the non-executable section.</summary>
    public const uint CodeRva = 0x100;
    public const uint CodeSize = 0xF00;
    public const uint DataRva = 0x1000;
    public const uint DataSize = 0x400;

    /// <summary>An RVA in the data section, which no patch may be written to.</summary>
    public const uint AddressInData = DataRva + 0x40;

    /// <summary><c>IMAGE_SCN_CNT_CODE | IMAGE_SCN_MEM_EXECUTE</c>.</summary>
    private const uint CodeCharacteristics = 0x00000020 | 0x20000000;

    /// <summary><c>IMAGE_SCN_CNT_INITIALIZED_DATA | IMAGE_SCN_MEM_READ</c>.</summary>
    private const uint DataCharacteristics = 0x00000040 | 0x40000000;

    /// <summary>The size of the optional header, which the section table follows.</summary>
    private const int OptionalHeaderSize = 0xF0;

    private const int NumberOfSections = 2;

    /// <summary>Builds an image that exports one name.</summary>
    /// <param name="exportName">The exported name.</param>
    /// <param name="functionRva">The export's RVA, which is in the export directory for a forwarder.</param>
    /// <param name="exportSize">The declared size of the export directory. An export whose RVA is inside it is a forwarder.</param>
    /// <param name="forwarder">The forwarder string to write, or <see langword="null"/> for none.</param>
    /// <param name="exportTable"><see langword="true"/> to declare an export directory; otherwise, <see langword="false"/>.</param>
    /// <returns>The image's bytes.</returns>
    public static byte[] Build(
        string exportName = "GetCursorPos",
        uint functionRva = FunctionRva,
        uint exportSize = 0x40,
        string? forwarder = null,
        bool exportTable = true)
    {
        var image = new byte[ImageSize];

        // The readers use only e_lfanew from the DOS header.
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x3C), 0x80);

        image[0x80] = (byte)'P';
        image[0x81] = (byte)'E';

        var optional = 0x80 + 24;

        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(optional), 0x20B);

        // The file header's section count and optional header size, which locate the section table.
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

    /// <summary>Writes the two section headers.</summary>
    /// <remarks>
    /// <c>IMAGE_SECTION_HEADER</c> is 40 bytes, with an 8-byte name at 0, <c>VirtualSize</c> at 8,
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
