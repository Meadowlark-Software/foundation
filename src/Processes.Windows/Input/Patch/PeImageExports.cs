using System.Text;

namespace Meadowlark.Foundation.Processes.Windows.Input.Patch;

/// <summary>Finds an export in a PE image's export directory, using only the image's bytes.</summary>
/// <remarks>
/// Forwarders are reported, not followed. The name table is searched linearly, because a malformed image may not be
/// sorted.
/// </remarks>
internal sealed class PeImageExports : IPeImageExports
{
    /// <summary>The size of <c>IMAGE_EXPORT_DIRECTORY</c>, in bytes.</summary>
    private const int ExportDirectorySize = 40;

    private readonly IPeImageReader _pe;

    public PeImageExports(IPeImageReader pe)
    {
        _pe = pe;
    }

    /// <inheritdoc />
    public bool TryFind(ReadOnlySpan<byte> image, string exportName, out ExportTarget target)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exportName);

        target = default;

        var headers = _pe.ReadHeaders(image);

        var exportRva = _pe.ReadUInt32(image, headers.DataDirectories, "the export directory's RVA");
        var exportSize = _pe.ReadUInt32(image, headers.DataDirectories + 4, "the export directory's size");

        if (exportRva == 0 || exportSize == 0)
        {
            return false;
        }

        var directory = _pe.Slice(image, exportRva, ExportDirectorySize, "the export directory");

        var numberOfNames = _pe.ReadUInt32(image, directory + 24, "the export directory's name count");
        var functionsRva = _pe.ReadUInt32(image, directory + 28, "the export address table's RVA");
        var namesRva = _pe.ReadUInt32(image, directory + 32, "the export name table's RVA");
        var ordinalsRva = _pe.ReadUInt32(image, directory + 36, "the export ordinal table's RVA");

        // The directory's own extent, as a 64-bit bound: a forwarded entry is one whose address-table RVA falls
        // inside it. Widened because exportRva + exportSize is not overflow-free.
        var directoryEnd = (ulong)exportRva + exportSize;

        for (uint index = 0; index < numberOfNames; index++)
        {
            var nameRva = _pe.ReadUInt32(
                image,
                _pe.Slice(image, namesRva + (index * 4UL), 4, "the export name table"),
                "an exported name's RVA");

            if (!string.Equals(ReadAscii(image, nameRva, "an exported name"), exportName, StringComparison.Ordinal))
            {
                continue;
            }

            var ordinal = _pe.ReadUInt16(
                image,
                _pe.Slice(image, ordinalsRva + (index * 2UL), 2, "the export ordinal table"),
                "an export's ordinal");

            var functionRva = _pe.ReadUInt32(
                image,
                _pe.Slice(image, functionsRva + (ordinal * 4UL), 4, "the export address table"),
                "a forwarded-or-function RVA");

            var forwarded = functionRva >= exportRva && functionRva < directoryEnd;

            target = new ExportTarget(
                functionRva,
                forwarded ? ReadAscii(image, functionRva, "an export forwarder") : null);

            return true;
        }

        return false;
    }

    /// <summary>Reads a NUL-terminated ASCII string, the form of export and forwarder names.</summary>
    private string ReadAscii(ReadOnlySpan<byte> image, uint rva, string what)
    {
        var start = _pe.Slice(image, rva, 1, what);
        var terminator = image[start..].IndexOf((byte)0);

        if (terminator < 0)
        {
            throw new PeImageException(
                $"{what} at RVA 0x{rva:X} is not NUL-terminated within the {image.Length - start}-byte remainder " +
                "of the image, so its length is unknown and any string read from it would run into whatever " +
                "follows.");
        }

        return Encoding.ASCII.GetString(image.Slice(start, terminator));
    }
}
