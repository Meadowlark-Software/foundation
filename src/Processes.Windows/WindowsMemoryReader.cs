using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Meadowlark.Foundation.Processes.Windows;

/// <summary>Reads another process's memory, checking each region before it is read.</summary>
/// <remarks>
/// <para>
/// Each read rejects an implausible address, requires a committed, readable region, and requires the kernel to copy every
/// byte. A stale pointer into memory that is freed but still mapped still reads plausible but wrong values.
/// </para>
/// <para>
/// Disposing this reader closes the handle it owns.
/// </para>
/// </remarks>
internal sealed class WindowsMemoryReader : IDisposable, IMemoryReader, IMemoryReadCounter, IReadPasses
{
    /// <summary>The largest read, in bytes, that uses a stack buffer instead of allocating.</summary>
    private const int StackBufferLimit = 512;

    /// <summary>The number of bytes of a region a search reads at a time.</summary>
    /// <remarks>Four mebibytes measured fastest of the sizes tried; the best size depends on the machine.</remarks>
    public const int DefaultChunkSize = 4 << 20;

    /// <summary>Gets the number of threads a search uses: half the processors, from one to eight.</summary>
    /// <param name="processorCount">The number of logical processors.</param>
    /// <remarks>
    /// Half the processors leaves the target room to run; sixteen threads measured no faster than eight. One thread
    /// searches sequentially.
    /// </remarks>
    public static int ParallelismFor(int processorCount) =>
        Math.Clamp(processorCount / 2, 1, 8);

    /// <summary>The maximum number of regions one range check walks.</summary>
    private const int MaximumRegionsPerCheck = 256;

    private readonly SafeProcessHandle _process;

    private bool _disposed;

    private readonly ProcessMemoryCalls _calls;
    private readonly ReadPass _pass;

    /// <summary>Initializes a new instance of the <see cref="WindowsMemoryReader"/> class.</summary>
    /// <param name="process">The handle to read through, which this reader takes ownership of.</param>
    /// <param name="module">The module that addresses in messages are relative to.</param>
    /// <param name="chunkSize">The number of bytes of a region a search reads at a time.</param>
    /// <param name="parallelism">The number of threads a search uses; see <see cref="ParallelismFor"/>.</param>
    /// <exception cref="ArgumentException">The handle is closed or invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="chunkSize"/> or <paramref name="parallelism"/> is out of range.</exception>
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
                "The process handle is closed or invalid. Open the process first.", nameof(process));
        }

        _process = process;
        _calls = new ProcessMemoryCalls(process);
        _pass = new ReadPass(_calls);
        Module = module;
        ChunkSize = chunkSize;
        Parallelism = parallelism;

        // Each worker holds one buffer at a time, so a larger bucket would hold memory that a search cannot use.
        BufferPool = ArrayPool<byte>.Create(chunkSize, maxArraysPerBucket: Parallelism);
    }

    /// <summary>Gets the module that addresses in messages are relative to.</summary>
    public ModuleImage Module { get; }

    /// <summary>Gets the number of bytes of a region a search reads at a time.</summary>
    public int ChunkSize { get; }

    /// <summary>Gets the number of threads a search uses, which is at least one.</summary>
    public int Parallelism { get; }

    /// <inheritdoc />
    /// <remarks>
    /// The pool holds one <see cref="ChunkSize"/> buffer per thread; <see cref="ArrayPool{T}.Shared"/> would allocate a new
    /// large buffer for each chunk.
    /// </remarks>
    public ArrayPool<byte> BufferPool { get; }

    /// <inheritdoc />
    public MemoryReadCounts Counts => _calls.Counts;

    /// <inheritdoc />
    public IDisposable BeginPass() => _pass.Begin();

    /// <inheritdoc />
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

    /// <inheritdoc />
    public byte[] ReadBytes(nint address, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        var buffer = new byte[count];
        Read(address, buffer);
        return buffer;
    }

    /// <inheritdoc />
    public nint EnsurePointer(nint value, string what)
    {
        var reason = AddressValidation.Describe(value);

        if (reason is not null)
        {
            throw new MemoryReadException(
                $"Cannot use {what}, because {reason}.",
                value,
                0,
                0);
        }

        return value;
    }

    /// <inheritdoc />
    public void Read(nint address, Span<byte> destination)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (destination.Length == 0)
        {
            throw new ArgumentException("The destination must not be empty.", nameof(destination));
        }

        EnsurePlausible(address, destination.Length);

        if (_pass.TryRead(address, destination))
        {
            return;
        }

        var start = (ulong)address;
        var trusted = _pass.Covers(start, start + (ulong)destination.Length);

        if (!trusted)
        {
            EnsureReadable(address, (nuint)destination.Length);

            // The check remembered the region, so its page can now be cached.
            if (_pass.TryRead(address, destination))
            {
                return;
            }
        }

        if (!_calls.TryRead(address, destination, out var read, out var error))
        {
            // The region may have changed since it was checked. If so, checking it again throws an exception that says why.
            if (trusted)
            {
                EnsureReadable(address, (nuint)destination.Length);
            }

            throw new MemoryReadException(
                $"Reading {destination.Length} byte(s) at {Module.Describe(address)} failed with " +
                $"{NativeMethods.DescribeError(error)}.",
                address,
                destination.Length,
                error);
        }

        if (read != (nuint)destination.Length)
        {
            // Windows documents that a read copies all or nothing, but a short read must never pass as a success.
            throw new MemoryReadException(
                $"Reading {destination.Length} byte(s) at {Module.Describe(address)} returned only {read} byte(s).",
                address,
                destination.Length,
                0);
        }
    }

    /// <inheritdoc />
    public MemoryRegion Query(nint address) => QueryPlatform(address).ToPortable();

    /// <inheritdoc />
    public string Describe(MemoryRegion region) => QueryPlatform(region.BaseAddress).Describe();

    /// <summary>Gets the Windows description of the region that contains an address.</summary>
    /// <exception cref="MemoryReadException">The address is implausible, or is in no region.</exception>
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
                ". The address is not in a mapped region.",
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

        for (var visited = 0; visited < maximum && address <= AddressValidation.MaximumUserAddress; visited++)
        {
            WindowsPlatformRegion windowsPlatform;

            try
            {
                windowsPlatform = QueryPlatform((nint)(long)address);
            }
            catch (MemoryReadException)
            {
                // No region has this address, so its size is unknown. Step one page; `maximum` bounds the walk.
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
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_pass.Covers((ulong)address, (ulong)address + 1))
        {
            return true;
        }

        try
        {
            var region = Query(address);

            if (region.IsReadable)
            {
                _pass.Remember(region);
            }

            return region.IsReadable;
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

    /// <summary>Throws if a value cannot be an address, before the kernel is called.</summary>
    private void EnsurePlausible(nint address, int size)
    {
        var reason = AddressValidation.Describe(address);

        if (reason is not null)
        {
            throw new MemoryReadException(
                $"Cannot read {size} byte(s) at {Module.Describe(address)}, because {reason}.",
                address,
                size,
                0);
        }
    }

    /// <summary>Throws if any byte of a range is not in a committed, readable region.</summary>
    /// <remarks>
    /// <c>ReadProcessMemory</c> would fail anyway; this check names the reason, such as a reserved or guard page, instead of
    /// <c>ERROR_PARTIAL_COPY</c>. A readable region is remembered for the rest of the pass.
    /// </remarks>
    private void EnsureReadable(nint address, nuint length)
    {
        var remaining = length;
        var current = (ulong)address;

        for (var visited = 0; remaining > 0 && visited < MaximumRegionsPerCheck; visited++)
        {
            // The exception message needs the Windows state and protection, which `MemoryRegion` does not carry.
            var platform = QueryPlatform((nint)(long)current);
            var region = platform.ToPortable();

            if (!region.IsReadable)
            {
                throw new MemoryReadException(
                    $"The range starting at {Module.Describe((nint)(long)current)} is in an unreadable region " +
                    $"({platform.Describe()}). Only committed memory without PAGE_NOACCESS or PAGE_GUARD can be read.",
                    (nint)(long)current,
                    checked((int)remaining),
                    0);
            }

            _pass.Remember(region);

            var offset = current - (ulong)region.BaseAddress;
            var available = region.Size - offset;

            if (available == 0)
            {
                break;
            }

            var taken = Math.Min(available, remaining);
            remaining -= (nuint)taken;
            current += taken;
        }

        if (remaining > 0)
        {
            throw new MemoryReadException(
                $"{remaining} byte(s) of the read starting at {Module.Describe(address)} are not covered by its first " +
                $"{MaximumRegionsPerCheck} readable regions.",
                address,
                checked((int)length),
                0);
        }
    }
}
