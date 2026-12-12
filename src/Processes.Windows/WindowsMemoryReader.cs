using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>
/// Read-only access to another process's memory, one checked region at a time.
/// </summary>
/// <remarks>
/// <para>
/// Every read validates first: implausible addresses are rejected, the region must be committed and readable, and the
/// kernel's byte count must match. A stale pointer into freed-but-mapped memory still reads plausible garbage.
/// </para>
/// <para>
/// Disposing this reader closes the handle it owns.
/// </para>
/// </remarks>
internal sealed class WindowsMemoryReader : IDisposable, IMemoryReader, IMemoryReadCounter, IReadPasses
{
    /// <summary>
    /// Reads at or below this size go through the stack rather than the heap.
    /// </summary>
    /// <remarks>Keeps per-frame struct reads off the heap; larger reads allocate.</remarks>
    private const int StackBufferLimit = 512;

    /// <summary>
    /// How much of a region one search reads per pass, before any target is consulted.
    /// </summary>
    /// <remarks>
    /// Four mebibytes measured best of the swept sizes; the balance depends on the machine and page residency.
    /// </remarks>
    public const int DefaultChunkSize = 4 << 20;

    /// <summary>
    /// How many workers a search divides the target's regions between, for a host with this many processors.
    /// </summary>
    /// <param name="processorCount">The host's logical processor count, which arrives from the composition root.</param>
    /// <remarks>
    /// A search is latency-bound, so threads overlap the per-read wait; eight is the cap because sixteen measured no faster.
    /// Half the processors, to leave the target its frame rate. One restores the sequential search exactly.
    /// </remarks>
    public static int ParallelismFor(int processorCount) =>
        Math.Clamp(processorCount / 2, 1, 8);

    /// <summary>How many regions one range check may walk before giving up.</summary>
    private const int MaximumRegionsPerCheck = 256;

    private readonly SafeProcessHandle _process;

    /// <summary>
    /// Where the chunk buffers come from, sized for this reader's chunk and its worker count.
    /// </summary>
    /// <remarks>
    /// <see cref="ArrayPool{T}.Shared"/> would allocate a fresh large object per chunk; this pool has one
    /// <see cref="ChunkSize"/> slot per worker.
    /// </remarks>
    private bool _disposed;

    private readonly ProcessMemoryCalls _calls;
    private readonly ReadPass _pass;

    /// <param name="process">The handle to read through. This reader takes ownership of it.</param>
    /// <param name="module">The image addresses are reported against, for messages only.</param>
    /// <param name="chunkSize">How much of a region one search reads per pass.</param>
    /// <param name="parallelism">
    /// How many workers a search divides the regions between; required because it is a property of the machine (see
    /// <see cref="ParallelismFor"/>).
    /// </param>
    /// <exception cref="ArgumentException">The handle is closed or invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The chunk size or the worker count cannot describe a search.</exception>
    public WindowsMemoryReader(
        SafeProcessHandle process,
        ModuleImage module,
        int chunkSize,
        int parallelism)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunkSize);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(parallelism);

        if (process.IsInvalid || process.IsClosed)
        {
            throw new ArgumentException(
                "The process handle is closed, so every read through this reader would fail with a " +
                "misleading error. Open the process first.", nameof(process));
        }

        _process = process;
        _calls = new ProcessMemoryCalls(process);
        _pass = new ReadPass(_calls);
        Module = module;
        ChunkSize = chunkSize;
        Parallelism = parallelism;

        // One buffer per worker: a share is scanned by one worker and the buffer is held for the
        // whole of one region, so a bucket larger than that would hold memory a search cannot use.
        BufferPool = ArrayPool<byte>.Create(chunkSize, maxArraysPerBucket: Parallelism);
    }

    /// <summary>The image addresses in failures are named against.</summary>
    public ModuleImage Module { get; }

    /// <summary>How much of a region one search reads per pass.</summary>
    public int ChunkSize { get; }

    /// <summary>How many workers a search divides the regions between. Never less than one.</summary>
    public int Parallelism { get; }

    /// <inheritdoc />
    public ArrayPool<byte> BufferPool { get; }

    /// <inheritdoc />
    public MemoryReadCounts Counts => _calls.Counts;

    /// <inheritdoc />
    public IDisposable BeginPass() => _pass.Begin();

    /// <summary>Reads one unmanaged struct from the target, in a single checked read.</summary>
    /// <exception cref="MemoryReadException">
    /// The address cannot be one, its region is not readable, or the kernel returned fewer bytes than
    /// were asked for.
    /// </exception>
    public T Read<T>(nint address)
        where T : unmanaged
    {
        var size = Unsafe.SizeOf<T>();

        if (size <= 0)
        {
            throw new ArgumentException($"{typeof(T).Name} has no bytes to read.", nameof(T));
        }

        if (size <= StackBufferLimit)
        {
            Span<byte> buffer = stackalloc byte[size];
            Read(address, buffer);
            return MemoryMarshal.Read<T>(buffer);
        }

        var heap = new byte[size];
        Read(address, heap);
        return MemoryMarshal.Read<T>(heap);
    }

    /// <summary>Reads exactly <paramref name="count"/> bytes, or throws.</summary>
    /// <exception cref="MemoryReadException">Any part of the range could not be read.</exception>
    public byte[] ReadBytes(nint address, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        var buffer = new byte[count];
        Read(address, buffer);
        return buffer;
    }

    /// <summary>Refuses a value that cannot be an address, naming it and what it was supposed to be.</summary>
    /// <exception cref="MemoryReadException">The value cannot be an address.</exception>
    /// <remarks>
    /// Public so a caller that read a pointer out of a struct it assembled itself can apply the same
    /// check without a second read.
    /// </remarks>
    public nint EnsurePointer(nint value, string what)
    {
        var reason = AddressValidation.Describe((long)value);

        if (reason is not null)
        {
            throw new MemoryReadException(
                $"Refusing to use {what}, because {reason}. A pointer read through a stale offset lands " +
                "somewhere plausible rather than nowhere, so an implausible value is refused before " +
                "anything is read through it.",
                value,
                0,
                0);
        }

        return value;
    }

    /// <summary>Reads <paramref name="destination"/>.Length bytes into <paramref name="destination"/>.</summary>
    /// <exception cref="MemoryReadException">The range is not readable, or was not fully transferred.</exception>
    public void Read(nint address, Span<byte> destination)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (destination.Length == 0)
        {
            throw new ArgumentException("A read of zero bytes would report success without reading anything.", nameof(destination));
        }

        EnsurePlausible(address, destination.Length);

        if (_pass.TryRead(address, destination))
        {
            return;
        }

        var start = (ulong)(long)address;
        var trusted = _pass.Covers(start, start + (ulong)destination.Length);

        if (!trusted)
        {
            EnsureReadable(address, (nuint)destination.Length);

            // The check just remembered the region, so the page can serve this read and the next.
            if (_pass.TryRead(address, destination))
            {
                return;
            }
        }

        if (!_calls.TryRead(address, destination, out var read, out var error))
        {
            // A region trusted from earlier in the pass may have changed since: the fresh check names why.
            if (trusted)
            {
                EnsureReadable(address, (nuint)destination.Length);
            }

            throw new MemoryReadException(
                $"Reading {destination.Length} byte(s) at {Module.Describe(address)} failed with " +
                $"{NativeMethods.DescribeError(error)}. The kernel verifies the whole range before transferring " +
                "anything, so this is a failure to read all of it rather than a partial result.",
                address,
                destination.Length,
                error);
        }

        if (read != (nuint)destination.Length)
        {
            // Belt and braces: the documented contract is all-or-nothing, and a short count that
            // looked like success is the failure this library exists to refuse.
            throw new MemoryReadException(
                $"Reading {destination.Length} byte(s) at {Module.Describe(address)} reported " +
                $"{read} byte(s) transferred, which is a partial struct rather than a reading.",
                address,
                destination.Length,
                0);
        }
    }

    /// <inheritdoc />
    public MemoryRegion Query(nint address) => QueryPlatform(address).ToPortable();

    /// <inheritdoc />
    public string Describe(MemoryRegion region) => QueryPlatform(region.BaseAddress).Describe();

    /// <summary>
    /// Asks the kernel what it knows about the region containing an address, in this platform's own words.
    /// </summary>
    /// <remarks>
    /// Keeps the platform encoding in this project: <c>EnsureReadable</c> quotes the raw words, and no outside caller gets
    /// them.
    /// </remarks>
    /// <exception cref="MemoryReadException">The address cannot be one, or has no region.</exception>
    private WindowsPlatformRegion QueryPlatform(nint address)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsurePlausible(address, 0);

        var size = (nuint)Unsafe.SizeOf<NativeMethods.MemoryBasicInformation>();
        var written = _calls.Query(address, out var information, out var error);

        if (written != size)
        {
            throw new MemoryReadException(
                $"VirtualQueryEx at {Module.Describe(address)} returned {written} of {size} bytes" +
                (written == 0 ? $" ({NativeMethods.DescribeError(error)})" : string.Empty) +
                ", so nothing is mapped there. A partial fill returns a smaller non-zero number, which " +
                "is why the size is compared rather than the result being checked for non-zero.",
                address,
                0,
                error);
        }

        return new WindowsPlatformRegion(
            BaseAddress: information.BaseAddress,
            Size: information.RegionSize,
            State: information.State,
            Protect: information.Protect,
            Type: information.Type);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _process.Dispose();
    }

    /// <inheritdoc />
    public IEnumerable<MemoryRegion> Regions(MemoryScope scope, int maximum = 200_000)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        ObjectDisposedException.ThrowIf(_disposed, this);

        var address = (ulong)AddressValidation.MinimumPlausibleAddress;

        for (var visited = 0; visited < maximum && address <= (ulong)AddressValidation.MaximumUserAddress; visited++)
        {
            // The platform's own form: this walk filters on what it decodes to and never returns
            // the raw words.
            WindowsPlatformRegion windowsPlatform;

            try
            {
                windowsPlatform = QueryPlatform((nint)(long)address);
            }
            catch (MemoryReadException)
            {
                // Nothing is mapped at this address at all, so a page at a time is the only way to
                // step past it; the region cap bounds the walk.
                address += 0x1000;
                continue;
            }

            var region = windowsPlatform.ToPortable();
            var size = (ulong)region.Size;

            if (size == 0)
            {
                address += 0x1000;
                continue;
            }

            if (region.IsReadable && region.Matches(scope))
            {
                yield return region;
            }

            address += size;
        }
    }

    /// <inheritdoc />
    public MemorySearchResult FindBytes(
        ReadOnlySpan<byte> needle,
        MemoryScope scope,
        int maximum = 8,
        long maximumBytes = IMemoryReader.DefaultMaximumSearchBytes) =>
        RegionSearch.FindBytes(this, needle, scope, maximum, maximumBytes);

    /// <inheritdoc />
    public PointerSearchResult FindPointersTo(
        IReadOnlyCollection<nint> values,
        MemoryScope scope,
        int maximum = 64,
        long maximumBytes = IMemoryReader.DefaultMaximumSearchBytes) =>
        RegionSearch.FindPointersTo(this, values, scope, maximum, maximumBytes);

    /// <inheritdoc />
    public PointerSearchResult FindPointersInto(
        nint start,
        long length,
        MemoryScope scope,
        int maximum = 64,
        long maximumBytes = IMemoryReader.DefaultMaximumSearchBytes) =>
        RegionSearch.FindPointersInto(this, start, length, scope, maximum, maximumBytes);

    /// <inheritdoc />
    public ChildSearchResult FindChild(
        nint parent,
        int? backOffset,
        int span,
        MemoryScope scope,
        int maximum = 64,
        long maximumBytes = IMemoryReader.DefaultMaximumSearchBytes) =>
        RegionSearch.FindChild(this, parent, backOffset, span, scope, maximum, maximumBytes);

    /// <inheritdoc />
    public bool IsMapped(nint address)
    {
        try
        {
            return Query(address).IsReadable;
        }
        catch (MemoryReadException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public ChunkReader ChunksOf(MemoryRegion region) =>
        (offset, destination) =>
        {
            try
            {
                Read(region.BaseAddress + (nint)offset, destination);
                return true;
            }
            catch (MemoryReadException)
            {
                return false;
            }
        };

    /// <summary>Refuses an address that cannot be one before the kernel is asked anything.</summary>
    private void EnsurePlausible(nint address, int size)
    {
        var reason = AddressValidation.Describe((long)address);

        if (reason is not null)
        {
            throw new MemoryReadException(
                $"Refusing to read {size} byte(s) at {Module.Describe(address)}, because {reason}.",
                address,
                size,
                0);
        }
    }

    /// <summary>
    /// Whether every byte of a range sits in a committed, readable region.
    /// </summary>
    /// <remarks>
    /// Diagnostics only: <c>ReadProcessMemory</c> fails by itself, guard pages included, which it leaves guarded; the walk
    /// names the reason (reserved, guard page) instead of an opaque <c>ERROR_PARTIAL_COPY</c>. Bounded so a broken query
    /// cannot loop forever. A readable region is remembered for the rest of the pass.
    /// </remarks>
    private void EnsureReadable(nint address, nuint length)
    {
        var remaining = length;
        var current = (ulong)(long)address;

        for (var visited = 0; remaining > 0 && visited < MaximumRegionsPerCheck; visited++)
        {
            // The raw form as well as the portable one: the refusal below quotes the kernel's own state
            // and protection, because "that page is a guard page" is evidence and "it cannot be read" is
            // not.
            var platform = QueryPlatform((nint)(long)current);
            var region = platform.ToPortable();

            if (!region.IsReadable)
            {
                throw new MemoryReadException(
                    $"The range starting at {Module.Describe((nint)(long)current)} is in a region that is " +
                    $"{platform.Describe()}, which cannot be read: " +
                    "only committed memory without PAGE_NOACCESS or PAGE_GUARD can be.",
                    (nint)(long)current,
                    checked((int)remaining),
                    0);
            }

            _pass.Remember(region);

            var offset = current - (ulong)(long)region.BaseAddress;
            var available = (ulong)region.Size - offset;

            if (available == 0)
            {
                break;
            }

            var taken = Math.Min(available, (ulong)remaining);
            remaining -= (nuint)taken;
            current += taken;
        }

        if (remaining > 0)
        {
            throw new MemoryReadException(
                $"{remaining} byte(s) of the read starting at {Module.Describe(address)} are not covered by " +
                $"a readable region after {MaximumRegionsPerCheck} of them, so the range is not mapped.",
                address,
                checked((int)length),
                0);
        }
    }
}
