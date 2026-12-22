using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests that a patch saves, replaces, and restores a target's bytes, and which pages it can be written to.</summary>
/// <remarks>
/// <c>WriteProcessMemory</c> writes to a private copy of a mapped image page without <c>VirtualProtectEx</c>, but refuses a
/// private <c>PAGE_READONLY</c> page. Testing that a patched image page is private to its process would need a second
/// process, so these tests do not cover it.
/// </remarks>
[Collection(PatchedUser32CollectionDefinition.Name)]
public sealed partial class RemotePatchTests
{
    private const int PageSize = 0x1000;

    private const uint MemCommit = 0x1000;
    private const uint MemReserve = 0x2000;
    private const uint MemRelease = 0x8000;

    /// <summary><c>PAGE_READONLY</c> and <c>PAGE_READWRITE</c>.</summary>
    private const uint PageReadOnly = 0x02;
    private const uint PageReadWrite = 0x04;

    /// <summary>The stub to write over <c>SetCursorPos</c>: <c>mov eax, 1; ret</c>.</summary>
    private static readonly byte[] NoOpStub = [0xB8, 0x01, 0x00, 0x00, 0x00, 0xC3];

    /// <remarks>If this write were refused, patching would need <c>VirtualProtectEx</c>.</remarks>
    [Fact]
    public void AModuleCodePageAcceptsAWriteWithNoProtectionCallFromUs()
    {
        using var readOnly = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var export = readOnly.Resolve(readOnly.Module("user32.dll"), "SetCursorPos");

        var pristine = readOnly.Read(export.Address, NoOpStub.Length);

        // If the stub were already in place, the assertions below would prove nothing.
        Assert.NotEqual(NoOpStub, pristine);

        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);
        using var patch = Inputs.Patcher().Apply(target, export.Address, NoOpStub, "user32!SetCursorPos");

        Assert.Equal(NoOpStub, readOnly.Read(export.Address, NoOpStub.Length));
        Assert.Equal(pristine, patch.Original.ToArray());

        patch.Restore();

        Assert.Equal(pristine, readOnly.Read(export.Address, NoOpStub.Length));
        Assert.True(patch.Restored);
    }

    [Fact]
    public void APrivateReadOnlyPageIsRefused()
    {
        var page = VirtualAlloc(0, PageSize, MemCommit | MemReserve, PageReadOnly);

        Assert.NotEqual(0, page);

        try
        {
            using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);

            Assert.Throws<Win32Exception>(() => target.Write(page, [0x90, 0x90, 0x90, 0x90]));
        }
        finally
        {
            Assert.True(VirtualFree(page, 0, MemRelease));
        }
    }

    /// <summary>A second restore does nothing, so that a caller can restore early inside a <c>using</c> statement.</summary>
    [Fact]
    public void RestoringAPatchTwiceIsNotAnError()
    {
        // A writable page is enough, because this tests only the patch's own state.
        var page = VirtualAlloc(0, PageSize, MemCommit | MemReserve, PageReadWrite);

        Assert.NotEqual(0, page);

        try
        {
            using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);
            var patch = Inputs.Patcher().Apply(target, page, [0x90], "a page this test allocated writable");

            patch.Restore();
            patch.Restore();

            Assert.True(patch.Restored);
            Assert.Equal(new byte[1], ReadAt(page, 1));
        }
        finally
        {
            Assert.True(VirtualFree(page, 0, MemRelease));
        }
    }

    [Fact]
    public void ARestoreThatFailedCanBeTriedAgain()
    {
        var page = VirtualAlloc(0, PageSize, MemCommit | MemReserve, PageReadWrite);

        Assert.NotEqual(0, page);

        try
        {
            using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);
            var patch = Inputs.Patcher().Apply(target, page, [0x90], "a page this test makes read-only");

            Assert.True(VirtualProtect(page, PageSize, PageReadOnly, out _));
            Assert.Throws<Win32Exception>(patch.Restore);
            Assert.False(patch.Restored);

            Assert.True(VirtualProtect(page, PageSize, PageReadWrite, out _));
            patch.Restore();

            Assert.True(patch.Restored);
            Assert.Equal(new byte[1], ReadAt(page, 1));
        }
        finally
        {
            Assert.True(VirtualFree(page, 0, MemRelease));
        }
    }

    /// <remarks>
    /// Whether Windows writes the first page before it refuses the second is up to it. Either way, no byte may be left
    /// changed, and the error is the one from the write.
    /// </remarks>
    [Fact]
    public void APatchThatCannotBeWrittenWholeLeavesTheOriginalBytes()
    {
        var pages = VirtualAlloc(0, 2 * PageSize, MemCommit | MemReserve, PageReadWrite);

        Assert.NotEqual(0, pages);

        try
        {
            Assert.True(VirtualProtect(pages + PageSize, PageSize, PageReadOnly, out _));

            using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);

            Assert.Throws<Win32Exception>(
                () => Inputs.Patcher().Apply(target, pages + PageSize - 2, [0x90, 0x90, 0x90, 0x90], "two pages"));

            Assert.Equal(new byte[4], ReadAt(pages + PageSize - 2, 4));
        }
        finally
        {
            Assert.True(VirtualFree(pages, 0, MemRelease));
        }
    }

    /// <remarks>Address 1 is unmapped in every process.</remarks>
    [Fact]
    public void AWriteToAnUnmappedAddressIsRefused()
    {
        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);

        Assert.Throws<Win32Exception>(() => target.Write(1, [0x90, 0x90]));
    }

    [Fact]
    public void APatchWithNoBytesIsRefused()
    {
        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);

        Assert.Throws<ArgumentOutOfRangeException>(() => target.Write(1, []));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Inputs.Patcher().Apply(target, 1, ReadOnlySpan<byte>.Empty, "nothing"));
    }

    [Fact]
    public void OpeningAProcessThatCannotExistIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Inputs.Processes(TestProcesses.Manager).Open(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Inputs.Processes(TestProcesses.Manager).OpenForWrite(0));

        // The open itself must fail, rather than the first read.
        Assert.Throws<InvalidOperationException>(() => Inputs.Processes(TestProcesses.Manager).Open(int.MaxValue));
    }

    private static byte[] ReadAt(nint address, int count)
    {
        var buffer = new byte[count];

        Marshal.Copy(address, buffer, 0, count);

        return buffer;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint VirtualAlloc(nint address, nuint size, uint allocationType, uint protect);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool VirtualFree(nint address, nuint size, uint freeType);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool VirtualProtect(nint address, nuint size, uint protect, out uint previous);
}
