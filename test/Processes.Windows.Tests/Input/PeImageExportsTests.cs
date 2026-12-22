using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests how exports are found in a PE image.</summary>
/// <remarks>
/// A wrong address would make a patch overwrite something else. Fixture images cover each branch, because a system DLL's
/// export table changes with the Windows build. The <c>user32.dll</c> tests compare with the address the loader reports,
/// because ASLR changes it at each restart.
/// </remarks>
public sealed class PeImageExportsTests
{
    private static readonly PeImageReader Reader = new();
    private static readonly PeImageExports Exports = new(Reader);
    private static readonly PeImageSections Sections = new(Reader);

    /// <remarks>
    /// A wrong RVA base, a missed forwarder, or a misread data-directory offset produces an address that looks valid.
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

        // The module is not freed, because user32 stays loaded for the life of the process anyway.
        var module = NativeLibrary.Load("user32.dll");
        var expected = NativeLibrary.GetExport(module, exportName);

        Assert.Equal(expected, resolved.Address);
    }

    /// <remarks>A patch may be written only to an executable section.</remarks>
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
            $"{resolved.Module.FileName}+0x{rva:X} is not executable code: " +
            $"{Sections.Describe(image, rva)}.");
    }

    /// <remarks>
    /// A forwarder names its target module without the extension, such as <c>WIN32U</c>, but the module list includes it.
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
        // The function's RVA, 0x400, is outside the 0x40-byte directory, so it is code rather than a forwarder string.
        var image = PeImageFixture.Build(exportSize: 0x40, functionRva: PeImageFixture.FunctionRva);

        Assert.True(Exports.TryFind(image, "GetCursorPos", out var target));
        Assert.False(target.IsForwarder);
        Assert.Equal(PeImageFixture.FunctionRva, target.Rva);
        Assert.Null(target.Forwarder);
    }

    /// <remarks>A patch written to a forwarder's RVA would corrupt the export table.</remarks>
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

    /// <summary>An image with no exports is a miss, not an error, because many modules have none.</summary>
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

    /// <summary>A 32-bit image is refused, because the stubs are x64 code.</summary>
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

    /// <remarks>Without the check, the name could include the bytes that follow it.</remarks>
    [Fact]
    public void AnUnterminatedExportNameIsRefused()
    {
        var image = PeImageFixture.Build();

        image.AsSpan(PeImageFixture.NameRva).Fill((byte)'A');

        AssertRefuses(image);
    }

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
