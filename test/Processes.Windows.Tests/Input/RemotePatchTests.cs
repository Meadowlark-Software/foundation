using System.ComponentModel;
using System.Runtime.InteropServices;
using Meadowlark.Foundation.Processes.Windows.Input.Patch;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>
/// Pins the write half: a patch saves what it replaces, lands where it was aimed, and comes back, and which pages it
/// can land in.
/// </summary>
/// <remarks>
/// <c>WriteProcessMemory</c> takes a mapped image page as a private copy-on-write copy, with no
/// <c>VirtualProtectEx</c>, and refuses a private <c>PAGE_READONLY</c> page; both halves are held so the first is not
/// generalised. That a patched page is private rather than shared needs a second process and is not tested here.
/// </remarks>
[Collection(PatchedUser32CollectionDefinition.Name)]
public sealed partial class RemotePatchTests
{
    private const int PageSize = 0x1000;

    private const uint MemCommit = 0x1000;
    private const uint MemReserve = 0x2000;
    private const uint MemRelease = 0x8000;

    /// <summary><c>PAGE_READONLY</c> and <c>PAGE_READWRITE</c>, so that no test changes a protection itself.</summary>
    private const uint PageReadOnly = 0x02;
    private const uint PageReadWrite = 0x04;

    /// <summary><c>mov eax, 1; ret</c>, the stub the write check applies to <c>SetCursorPos</c>.</summary>
    private static readonly byte[] NoOpStub = [0xB8, 0x01, 0x00, 0x00, 0x00, 0xC3];

    /// <summary>A module's read-only code page accepts the write, which is what makes patching possible at all.</summary>
    /// <remarks>
    /// Nothing here declares <c>VirtualProtectEx</c>, so a refusal here would mean the mechanism needs a
    /// protection call and a wider P/Invoke surface.
    /// </remarks>
    [Fact]
    public void AModuleCodePageAcceptsAWriteWithNoProtectionCallFromUs()
    {
        using var readOnly = Inputs.Processes(TestProcesses.Manager).Open(TestProcesses.SelfId);
        var export = readOnly.Resolve(readOnly.Module("user32.dll"), "SetCursorPos");

        var pristine = readOnly.Read(export.Address, NoOpStub.Length);

        // A stub already in place would make the assertions vacuous and is what a tool killed mid-patch leaves, so it is
        // refused loudly rather than restored silently.
        Assert.NotEqual(NoOpStub, pristine);

        using var target = Inputs.Processes(TestProcesses.Manager).OpenForWrite(TestProcesses.SelfId);
        using var patch = Inputs.Patcher().Apply(target, export.Address, NoOpStub, "user32!SetCursorPos");

        Assert.Equal(NoOpStub, readOnly.Read(export.Address, NoOpStub.Length));
        Assert.Equal(pristine, patch.Original.ToArray());

        patch.Restore();

        Assert.Equal(pristine, readOnly.Read(export.Address, NoOpStub.Length));
        Assert.True(patch.Restored);
    }

    /// <summary>A private read-only page is refused, and that is the boundary of what this mechanism can write.</summary>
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

    /// <summary>A second restore is not an error, because a <c>using</c> plus an early restore is the shape callers want.</summary>
    [Fact]
    public void RestoringAPatchTwiceIsNotAnError()
    {
        // A writable page rather than the module one: the property under test is the patch's bookkeeping, and
        // patching a real code page twice in one run would test that instead.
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

    /// <summary>Writing where no memory is mapped is refused rather than reported as a success.</summary>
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
        // A process id of zero is not a process, and a refusal here keeps every later call's failure meaning
        // what it says rather than being about a handle that was never valid.
        Assert.Throws<ArgumentOutOfRangeException>(() => Inputs.Processes(TestProcesses.Manager).Open(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Inputs.Processes(TestProcesses.Manager).OpenForWrite(0));

        // The refusal happens at the open, not at the first read that would blame an address; the process manager answers
        // "no process with that id" as an InvalidOperationException.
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
}
