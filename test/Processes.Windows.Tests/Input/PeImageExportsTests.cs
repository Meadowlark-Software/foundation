using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Pins the PE export parse, the half of patching where a wrong answer destroys something.</summary>
/// <remarks>
/// Fixture images give each branch a deterministic case, because a system DLL's export table changes with the
/// Windows build. The real <c>user32.dll</c> tests open their own process through <see cref="RemoteProcess"/>, the
/// path any target takes, and require the address the loader reports, since ASLR allows no other check.
/// </remarks>
public sealed class PeImageExportsTests
{
    private static readonly PeImageReader Reader = new();
    private static readonly PeImageExports Exports = new(Reader);
    private static readonly PeImageSections Sections = new(Reader);

    /// <summary>The four exports the patch set touches resolve to the addresses the loader reports.</summary>
    /// <remarks>
    /// A wrong RVA base, a missed forwarder or a misread data-directory offset all produce an address that looks fine.
    /// </remarks>
    [Theory]
    [InlineData("GetCursorPos")]
    [InlineData("SetCursorPos")]
    [InlineData("GetKeyState")]
    [InlineData("TrackMouseEvent")]
    public void AUser32ExportResolvesToTheAddressTheLoaderReports(string exportName)
    {
        using var self = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var user32 = self.Module("user32.dll");
        var resolved = self.Resolve(user32, exportName);

        // Loaded for the comparison and deliberately not freed: the loader has already mapped user32, so a free
        // would only decrement a count this test did not create.
        var module = NativeLibrary.Load("user32.dll");
        var expected = NativeLibrary.GetExport(module, exportName);

        Assert.Equal(expected, resolved.Address);
    }

    /// <summary>The resolved address is in a section the image marks executable, which is what a patch needs.</summary>
    /// <remarks>A build that moved one of these exports into data fails here rather than at the first write.</remarks>
    [Theory]
    [InlineData("GetCursorPos")]
    [InlineData("SetCursorPos")]
    [InlineData("GetKeyState")]
    [InlineData("TrackMouseEvent")]
    public void AUser32ExportResolvesIntoExecutableCode(string exportName)
    {
        using var self = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var user32 = self.Module("user32.dll");
        var resolved = self.Resolve(user32, exportName);
        var image = self.Read(user32.BaseAddress, user32.ImageSize);
        var rva = (uint)(resolved.Address - resolved.Module.BaseAddress);

        Assert.True(
            Sections.ContainsExecutableCode(image, rva),
            $"{resolved.Module.FileName}+0x{rva:X} resolved but is not executable code: " +
            $"{Sections.Describe(image, rva)}");
    }

    /// <summary>A module named without its extension resolves to the same module, which forwarders need.</summary>
    /// <remarks>
    /// A forwarder spells its target module as <c>WIN32U</c> while the module list always has the extension, so a
    /// comparison that required the extension could not follow a chain at all.
    /// </remarks>
    [Fact]
    public void AModuleNamedWithoutItsExtensionNamesTheSameModule()
    {
        using var self = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);

        Assert.Equal(self.Module("user32.dll").BaseAddress, self.Module("user32").BaseAddress);
    }

    [Fact]
    public void AnExportedFunctionResolvesToItsOwnOffset()
    {
        // A 0x40-byte directory means the function RVA at 0x400 falls outside it, which is what distinguishes
        // code from a forwarder string.
        var image = PeImageFixture.Build(exportSize: 0x40, functionRva: PeImageFixture.FunctionRva);

        Assert.True(Exports.TryFind(image, "GetCursorPos", out var target));
        Assert.False(target.IsForwarder);
        Assert.Equal(PeImageFixture.FunctionRva, target.Rva);
        Assert.Null(target.Forwarder);
    }

    /// <summary>A forwarded export is reported as a name rather than as an address, which stops a write into the export table.</summary>
    /// <remarks>
    /// The forwarder's RVA is a number in the address table, so the assertion is on
    /// <see cref="ExportTarget.IsForwarder"/> and the string, not on the RVA.
    /// </remarks>
    [Fact]
    public void AForwardedExportIsReportedAsANameRatherThanAsAnAddress()
    {
        var image = PeImageFixture.Build(
            functionRva: PeImageFixture.ForwarderRva,
            exportSize: 0x100,
            forwarder: "WIN32U.NtUserGetCursorPos");

        Assert.True(Exports.TryFind(image, "GetCursorPos", out var target));
        Assert.True(target.IsForwarder);
        Assert.Equal("WIN32U.NtUserGetCursorPos", target.Forwarder);
    }

    [Fact]
    public void AnUnexportedNameIsAMissRatherThanAFailure()
    {
        var image = PeImageFixture.Build();

        Assert.False(Exports.TryFind(image, "SetCursorPos", out _));
    }

    /// <summary>A module with no exports is a miss, because plenty of loaded modules have none.</summary>
    [Fact]
    public void AnImageWithNoExportDirectoryIsAMiss()
    {
        var image = PeImageFixture.Build(exportTable: false);

        Assert.False(Exports.TryFind(image, "GetCursorPos", out _));
    }

    [Fact]
    public void AnImageWithoutAPeSignatureIsRefused()
    {
        var image = PeImageFixture.Build();

        image[0x80] = (byte)'X';

        AssertRefuses(image);
    }

    /// <summary>A 32-bit image is refused by name rather than parsed, because the stubs are x64.</summary>
    /// <remarks>
    /// A PE32 image's <c>DataDirectory</c> starts 16 bytes earlier than a PE32+ one's, so the 64-bit offset would read
    /// unrelated bytes.
    /// </remarks>
    [Fact]
    public void AThirtyTwoBitImageIsRefusedByNameRatherThanParsed()
    {
        var image = PeImageFixture.Build();

        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x80 + 24), 0x10B);

        AssertRefuses(image);
    }

    [Fact]
    public void AnImageShorterThanItsOwnHeadersIsRefused()
    {
        AssertRefuses(new byte[16]);
    }

    /// <summary>A name whose terminator is missing is refused, because its length is unknown.</summary>
    /// <remarks>
    /// Without the check the read could return a name assembled from the export table's own bytes.
    /// </remarks>
    [Fact]
    public void AnUnterminatedExportNameIsRefused()
    {
        var image = PeImageFixture.Build();

        image.AsSpan(PeImageFixture.NameRva).Fill((byte)'A');

        AssertRefuses(image);
    }

    /// <summary>An image whose export directory runs off the end is refused rather than read past.</summary>
    [Fact]
    public void AnExportDirectoryPastTheEndOfTheImageIsRefused()
    {
        var image = PeImageFixture.Build();

        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x80 + 24 + 112), 0xFFFF_0000);

        AssertRefuses(image);
    }

    private static void AssertRefuses(byte[] image) =>
        Assert.Throws<PeImageException>(() =>
        {
            Exports.TryFind(image, "GetCursorPos", out _);
        });
}
