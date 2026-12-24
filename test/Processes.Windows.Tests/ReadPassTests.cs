using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Meadowlark.Foundation.Processes.Windows.Tests;

/// <summary>Tests what a read pass reuses and what it must not, by reading this test process's own pages.</summary>
[SuppressMessage(
    "ApiDesign",
    "RS0030:Do not use banned APIs",
    Justification = "The reader is tested against this process's own pages, through its real handle.")]
public sealed partial class ReadPassTests : IDisposable
{
    private const uint CommitAndReserve = 0x3000;
    private const uint Release = 0x8000;
    private const uint ReadWrite = 0x04;
    private const uint Guard = 0x100;
    private const int Page = 4096;

    private readonly Process _self = Process.GetCurrentProcess();
    private readonly WindowsMemoryReader _reader;

    /// <summary>Two committed pages; each test chooses whether the second is a guard page.</summary>
    private readonly nint _pages;

    public ReadPassTests()
    {
        _reader = new WindowsMemoryReader(
            new SafeProcessHandle(_self.Handle, ownsHandle: false),
            new ModuleImage("test", 0, 0),
            WindowsMemoryReader.DefaultChunkSize,
            parallelism: 1);
        _pages = VirtualAlloc(0, 2 * Page, CommitAndReserve, ReadWrite);
        Assert.NotEqual(0, _pages);
    }

    public void Dispose()
    {
        _reader.Dispose();
        VirtualFree(_pages, 0, Release);
        _self.Dispose();
    }

    [Fact]
    public void WithoutAPassEveryReadIsCheckedAndReadOnItsOwn()
    {
        var before = _reader.Counts;

        ReadThree();

        Assert.Equal(new MemoryReadCounts(Reads: 3, Queries: 3, Bytes: 12), _reader.Counts.Since(before));
    }

    [Fact]
    public void InAPassReadsInOnePageCostOneCheckAndOnePageRead()
    {
        using var pass = _reader.BeginPass();
        var before = _reader.Counts;

        Assert.Equal([11, 22, 33], ReadThree());
        Assert.Equal(new MemoryReadCounts(Reads: 1, Queries: 1, Bytes: Page), _reader.Counts.Since(before));
    }

    [Fact]
    public void InAPassAPageReadsAsOfItsFirstReadAndAfterThePassItIsReadAfresh()
    {
        Marshal.WriteInt32(_pages, 1);

        using (_reader.BeginPass())
        {
            Assert.Equal(1, _reader.Read<int>(_pages));
            Marshal.WriteInt32(_pages, 2);
            Assert.Equal(1, _reader.Read<int>(_pages));
        }

        Assert.Equal(2, _reader.Read<int>(_pages));
    }

    [Fact]
    public void APassBegunInsideAnotherReusesItsPagesAndLeavesThemToIt()
    {
        Marshal.WriteInt32(_pages, 1);

        using var outer = _reader.BeginPass();
        Assert.Equal(1, _reader.Read<int>(_pages));
        Marshal.WriteInt32(_pages, 2);
        var before = _reader.Counts;

        using (_reader.BeginPass())
        {
            Assert.Equal(1, _reader.Read<int>(_pages));
        }

        Assert.Equal(1, _reader.Read<int>(_pages));
        Assert.Equal(new MemoryReadCounts(Reads: 0, Queries: 0, Bytes: 0), _reader.Counts.Since(before));
    }

    [Fact]
    public void APassBegunAfterTheOutermostOneEndsReadsMemoryAgain()
    {
        Marshal.WriteInt32(_pages, 1);

        using (_reader.BeginPass())
        using (_reader.BeginPass())
        {
            Assert.Equal(1, _reader.Read<int>(_pages));
        }

        Marshal.WriteInt32(_pages, 2);

        using var next = _reader.BeginPass();

        Assert.Equal(2, _reader.Read<int>(_pages));
    }

    [Fact]
    public void DisposingAScopeTwiceDoesNotEndThePassItJoined()
    {
        Marshal.WriteInt32(_pages, 1);

        using var outer = _reader.BeginPass();
        Assert.Equal(1, _reader.Read<int>(_pages));
        Marshal.WriteInt32(_pages, 2);

        var inner = _reader.BeginPass();
        inner.Dispose();
        inner.Dispose();

        Assert.Equal(1, _reader.Read<int>(_pages));
    }

    [Fact]
    public void InAPassAReadAcrossTwoPagesIsReadWhole()
    {
        Marshal.WriteInt64(_pages + Page - 4, 0x1122334455667788);

        using var pass = _reader.BeginPass();

        Assert.Equal(0x1122334455667788, _reader.Read<long>(_pages + Page - 4));
    }

    [Fact]
    public void InAPassAGuardPageBesideAReadPageIsRefusedAndKeepsItsGuard()
    {
        Assert.True(VirtualProtect(_pages + Page, Page, ReadWrite | Guard, out _));

        using var pass = _reader.BeginPass();

        Assert.Equal(11, ReadThree()[0]);
        Assert.Throws<MemoryReadException>(() => _reader.Read<int>(_pages + Page));
        Assert.Throws<MemoryReadException>(() => _reader.Read<long>(_pages + Page - 4));
        Assert.False(_reader.Query(_pages + Page).IsReadable);
    }

    [Fact]
    public void InAPassAMappedCheckAndAReadShareOneQuery()
    {
        using var pass = _reader.BeginPass();
        var before = _reader.Counts;

        Assert.True(_reader.IsMapped(_pages));
        ReadThree();
        Assert.True(_reader.IsMapped(_pages + 8));

        Assert.Equal(new MemoryReadCounts(Reads: 1, Queries: 1, Bytes: Page), _reader.Counts.Since(before));
    }

    [Fact]
    public void WithoutAPassEveryMappedCheckAsksAgain()
    {
        var before = _reader.Counts;

        Assert.True(_reader.IsMapped(_pages));
        Assert.True(_reader.IsMapped(_pages));

        Assert.Equal(new MemoryReadCounts(Reads: 0, Queries: 2, Bytes: 0), _reader.Counts.Since(before));
    }

    [Fact]
    public void InAPassAGuardPageBesideAMappedOneIsNotMapped()
    {
        Assert.True(VirtualProtect(_pages + Page, Page, ReadWrite | Guard, out _));

        using var pass = _reader.BeginPass();

        Assert.True(_reader.IsMapped(_pages));
        Assert.False(_reader.IsMapped(_pages + Page));
    }

    [Fact]
    public void AnUncheckedKernelReadOfAGuardPageFailsAsAPartialCopyAndLeavesTheGuard()
    {
        Assert.True(VirtualProtect(_pages + Page, Page, ReadWrite | Guard, out _));

        var buffer = new byte[4];
        var succeeded = ReadProcessMemory(_self.Handle, _pages + Page, buffer, (nuint)buffer.Length, out var read);
        var error = Marshal.GetLastPInvokeError();

        Assert.False(succeeded);
        Assert.Equal(0u, (uint)read);
        Assert.Equal(299, error);
        Assert.False(_reader.Query(_pages + Page).IsReadable);
    }

    /// <summary>Writes three values into the first page and reads them back.</summary>
    private int[] ReadThree()
    {
        Marshal.WriteInt32(_pages + 0x10, 11);
        Marshal.WriteInt32(_pages + 0x200, 22);
        Marshal.WriteInt32(_pages + 0xFF0, 33);

        return [_reader.Read<int>(_pages + 0x10), _reader.Read<int>(_pages + 0x200), _reader.Read<int>(_pages + 0xFF0)];
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint VirtualAlloc(nint address, nuint size, uint allocationType, uint protect);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    // Only Dispose calls it, and it can do nothing about a failure.
    // ReSharper disable once UnusedMethodReturnValue.Local
    private static partial bool VirtualFree(nint address, nuint size, uint freeType);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool VirtualProtect(nint address, nuint size, uint protect, out uint previous);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReadProcessMemory(nint process, nint address, byte[] buffer, nuint size, out nuint read);
}
