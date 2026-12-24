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
    private const uint ReadOnly = 0x02;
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
    public void WithoutAPassEachReadIsMadeOnItsOwnAndAsksNothingAboutItsRegion()
    {
        var before = _reader.Counts;

        ReadThree();

        Assert.Equal(new MemoryReadCounts(Reads: 3, Queries: 0, Bytes: 12), _reader.Counts.Since(before));
    }

    [Fact]
    public void InAPassReadsInOnePageCostOnePageRead()
    {
        using var pass = _reader.BeginPass();
        var before = _reader.Counts;

        Assert.Equal([11, 22, 33], ReadThree());
        Assert.Equal(new MemoryReadCounts(Reads: 1, Queries: 0, Bytes: Page), _reader.Counts.Since(before));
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
    public void InAPassAMappedCheckAndAReadShareOnePageRead()
    {
        using var pass = _reader.BeginPass();
        var before = _reader.Counts;

        Assert.True(_reader.IsMapped(_pages));
        ReadThree();
        Assert.True(_reader.IsMapped(_pages + 8));

        Assert.Equal(new MemoryReadCounts(Reads: 1, Queries: 0, Bytes: Page), _reader.Counts.Since(before));
    }

    [Fact]
    public void InAPassAMappedCheckOfAPageAlreadyReadAsksNothing()
    {
        using var pass = _reader.BeginPass();
        ReadThree();
        var before = _reader.Counts;

        Assert.True(_reader.IsMapped(_pages + 8));

        Assert.Equal(new MemoryReadCounts(Reads: 0, Queries: 0, Bytes: 0), _reader.Counts.Since(before));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AValueThatCannotBeAnAddressIsNotMappedAndAsksNothing(bool inPass)
    {
        const nint TooLow = 0x10;

        using var pass = inPass ? _reader.BeginPass() : null;
        var before = _reader.Counts;

        Assert.False(_reader.IsMapped(0));
        Assert.False(_reader.IsMapped(TooLow));

        Assert.Equal(new MemoryReadCounts(Reads: 0, Queries: 0, Bytes: 0), _reader.Counts.Since(before));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFailedReadNamesTheStateOfTheRegionThatStoppedIt(bool inPass)
    {
        Assert.True(VirtualProtect(_pages + Page, Page, ReadWrite | Guard, out _));

        using var pass = inPass ? _reader.BeginPass() : null;

        // The read starts in the readable page, so the reason is in the second region and not in the first.
        var exception = Assert.Throws<MemoryReadException>(() => _reader.Read<long>(_pages + Page - 4));

        Assert.Contains("state 0x1000 protect 0x104", exception.Message, StringComparison.Ordinal);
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
    public void InAPassAReadOfAnUnreadablePageIsTriedOnce()
    {
        Assert.True(VirtualProtect(_pages + Page, Page, ReadWrite | Guard, out _));

        using var pass = _reader.BeginPass();
        var before = _reader.Counts;

        Assert.Throws<MemoryReadException>(() => _reader.Read<int>(_pages + Page));

        Assert.Equal(new MemoryReadCounts(Reads: 1, Queries: 1, Bytes: 0), _reader.Counts.Since(before));
    }

    [Fact]
    public void AReadPointerIsReturnedAndOneThatCannotBeAnAddressIsRefusedNamingWhereItWas()
    {
        const nint NotAnAddress = 0x10;

        IMemoryReader reader = _reader;
        Marshal.WriteIntPtr(_pages, _pages + 8);
        Marshal.WriteIntPtr(_pages + 8, NotAnAddress);

        Assert.Equal(_pages + 8, reader.ReadPointer(_pages));

        var exception = Assert.Throws<MemoryReadException>(() => reader.ReadPointer(_pages + 8));
        Assert.Contains($"the pointer at {reader.Module.Describe(_pages + 8)}, because 0x10 is below", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AReadPointerThatSucceedsAllocatesNothing()
    {
        IMemoryReader reader = _reader;
        Marshal.WriteIntPtr(_pages, _pages);

        // The first read can allocate once, such as for the methods it is the first to call.
        reader.ReadPointer(_pages);
        var before = GC.GetAllocatedBytesForCurrentThread();
        reader.ReadPointer(_pages);

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    [Fact]
    public void AValueLargerThanAPageIsReadWhole()
    {
        Marshal.WriteInt32(_pages, 11);
        Marshal.WriteInt32(_pages + Page + 4, 22);

        var value = _reader.Read<PageAndAHalf>(_pages);

        Assert.Equal(11, value.First);
        Assert.Equal(22, value.AfterThePage);
    }

    /// <summary>Represents a value that crosses into the second page.</summary>
    [StructLayout(LayoutKind.Explicit, Size = Page + (Page / 2))]
    private struct PageAndAHalf
    {
        [FieldOffset(0)]
        public int First;

        [FieldOffset(Page + 4)]
        public int AfterThePage;
    }

    [Fact]
    public void AReadAcrossHundredsOfReadableRegionsSucceeds()
    {
        const int Regions = 300;

        var pages = VirtualAlloc(0, Regions * Page, CommitAndReserve, ReadWrite);
        Assert.NotEqual(0, pages);

        try
        {
            // Windows starts a new region wherever protection changes.
            for (var page = 0; page < Regions; page += 2)
            {
                Assert.True(VirtualProtect(pages + (page * Page), Page, ReadOnly, out _));
            }

            Assert.Equal((nuint)Page, _reader.Query(pages).Size);
            Assert.Equal(Regions * Page, _reader.ReadBytes(pages, Regions * Page).Length);
        }
        finally
        {
            VirtualFree(pages, 0, Release);
        }
    }

    [Fact]
    public void AChunkIsReadWithoutAskingAboutItsRegion()
    {
        Marshal.WriteInt32(_pages + Page, 44);

        using var reader = SmallChunkReader();
        var chunks = reader.ChunksOf(reader.Query(_pages));
        var buffer = new byte[Page];
        var before = reader.Counts;

        Assert.True(chunks(0, buffer));
        Assert.True(chunks(Page, buffer));

        Assert.Equal(44, BitConverter.ToInt32(buffer));
        Assert.Equal(new MemoryReadCounts(Reads: 2, Queries: 0, Bytes: 2 * Page), reader.Counts.Since(before));
    }

    [Fact]
    public void AChunkThatBecomesAGuardPageDuringASearchIsUnreadableAndKeepsItsGuard()
    {
        using var reader = SmallChunkReader();
        var chunks = reader.ChunksOf(reader.Query(_pages));
        var buffer = new byte[Page];

        Assert.True(chunks(0, buffer));
        Assert.True(VirtualProtect(_pages + Page, Page, ReadWrite | Guard, out _));

        Assert.False(chunks(Page, buffer));
        Assert.False(reader.Query(_pages + Page).IsReadable);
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

    /// <summary>Creates a reader of this process whose chunks are one page, so that the two pages are two chunks.</summary>
    private WindowsMemoryReader SmallChunkReader() => new(
        new SafeProcessHandle(_self.Handle, ownsHandle: false),
        new ModuleImage("test", 0, 0),
        chunkSize: Page,
        parallelism: 1);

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
