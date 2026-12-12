using System.Buffers;

namespace Meadowlark.Foundation.Processes;

/// <summary>Reads and searches one process's memory, refusing a value it cannot stand behind.</summary>
public interface IMemoryReader
{
    /// <summary>
    /// How many bytes one search may read before it stops and reports what it has.
    /// </summary>
    /// <remarks>
    /// A runaway guard, not a coverage policy: it sits above any practical target's private memory, so it binds only on a
    /// runaway. <c>StoppedAtBudget</c> reports when it does.
    /// </remarks>
    const long DefaultMaximumSearchBytes = 16L << 30;

    /// <summary>The image addresses in failures are named against.</summary>
    ModuleImage Module { get; }

    /// <summary>How much of a region one search reads per pass.</summary>
    int ChunkSize { get; }

    /// <summary>How many workers a search divides the regions between. Never less than one.</summary>
    int Parallelism { get; }

    /// <summary>
    /// The chunk buffers a search reads through, sized to <see cref="ChunkSize"/> and to
    /// <see cref="Parallelism"/> workers.
    /// </summary>
    /// <remarks>
    /// Public so a caller with its own match loop can rent from it. Per instance, so two readers over two targets never
    /// share buffers.
    /// </remarks>
    ArrayPool<byte> BufferPool { get; }

    /// <summary>Reads one unmanaged struct from the target, in a single checked read.</summary>
    /// <exception cref="MemoryReadException">
    /// The address cannot be one, its region is not readable, or the kernel returned fewer bytes than
    /// were asked for.
    /// </exception>
    T Read<T>(nint address)
        where T : unmanaged;

    /// <summary>Reads <paramref name="destination"/>.Length bytes into <paramref name="destination"/>.</summary>
    /// <exception cref="MemoryReadException">The range is not readable, or was not fully transferred.</exception>
    void Read(nint address, Span<byte> destination);

    /// <summary>Reads exactly <paramref name="count"/> bytes, or throws.</summary>
    /// <exception cref="MemoryReadException">Any part of the range could not be read.</exception>
    byte[] ReadBytes(nint address, int count);

    // Defaults over Read<T> and EnsurePointer, so a recording logs what was read and replay matches on that, not on the
    // name the caller used.
    /// <summary>Reads one byte.</summary>
    /// <exception cref="MemoryReadException">The address is not readable.</exception>
    byte ReadByte(nint address) => Read<byte>(address);

    /// <summary>Reads an unsigned 16-bit integer.</summary>
    /// <exception cref="MemoryReadException">The address is not readable.</exception>
    ushort ReadUInt16(nint address) => Read<ushort>(address);

    /// <summary>Reads an unsigned 32-bit integer.</summary>
    /// <exception cref="MemoryReadException">The address is not readable.</exception>
    uint ReadUInt32(nint address) => Read<uint>(address);

    /// <summary>Reads a signed 32-bit integer.</summary>
    /// <exception cref="MemoryReadException">The address is not readable.</exception>
    int ReadInt32(nint address) => Read<int>(address);

    /// <summary>
    /// Reads a pointer without judging it, for the places where zero is meaningful.
    /// </summary>
    /// <remarks>
    /// A linked list ends at zero; the caller checks for zero, then validates with <see cref="IMemoryReader.EnsurePointer"/>.
    /// </remarks>
    nint ReadRawPointer(nint address) => Read<nint>(address);

    /// <summary>Reads a pointer and refuses an implausible one, naming where it came from.</summary>
    /// <exception cref="MemoryReadException">The value cannot be an address.</exception>
    nint ReadPointer(nint address) => EnsurePointer(Read<nint>(address), $"the pointer at {Module.Describe(address)}");

    /// <summary>Refuses a value that cannot be an address, naming it and what it was supposed to be.</summary>
    /// <exception cref="MemoryReadException">The value cannot be an address.</exception>
    /// <remarks>
    /// Public because a caller that has just read a pointer out of a struct it assembled itself — a
    /// scanned table entry, say — needs the same check without a second read.
    /// </remarks>
    nint EnsurePointer(nint value, string what);

    /// <summary>Asks the kernel what it knows about the region containing an address.</summary>
    /// <param name="address">An address to locate.</param>
    /// <exception cref="MemoryReadException">The address cannot be one, or has no region.</exception>
    MemoryRegion Query(nint address);

    /// <summary>
    /// This platform's own words about a region, for a message a person reads.
    /// </summary>
    /// <param name="region">A region this reader returned.</param>
    /// <remarks>
    /// <see cref="MemoryRegion"/> has no field for the kernel's state and protection words, which a diagnostic prints.
    /// </remarks>
    /// <exception cref="MemoryReadException">The address cannot be one, or has no region.</exception>
    string Describe(MemoryRegion region);

    /// <summary>Releases the reader and the process handle it owns.</summary>
    void Dispose();

    /// <summary>
    /// Every committed, readable region of the requested kinds, in address order.
    /// </summary>
    /// <param name="scope">Which kinds of region to yield.</param>
    /// <param name="maximum">How many regions to walk before giving up.</param>
    /// <remarks>
    /// Advances by each region's size, free ones included. Free and unreadable regions are never yielded, so a
    /// <c>PAGE_NOACCESS</c> gap does not end the walk.
    /// </remarks>
    IEnumerable<MemoryRegion> Regions(MemoryScope scope, int maximum = 200_000);

    /// <summary>The first addresses holding a byte sequence, in address order.</summary>
    /// <param name="needle">The bytes to look for.</param>
    /// <param name="scope">Which regions to search.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to read before stopping, for a bounded search.</param>
    /// <remarks>The byte budget is a parameter so the same search can be stopped early and its rate compared.</remarks>
    MemorySearchResult FindBytes(
        ReadOnlySpan<byte> needle,
        MemoryScope scope,
        int maximum = 8,
        long maximumBytes = DefaultMaximumSearchBytes);

    /// <summary>
    /// The addresses holding a pointer to any of <paramref name="values"/>, in one pass.
    /// </summary>
    /// <remarks>
    /// One pass for every value, stepping eight bytes because target-allocated pointers are 8-byte aligned.
    /// </remarks>
    /// <param name="values">The addresses to look for.</param>
    /// <param name="scope">Which regions to search.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to read before stopping, for a bounded search.</param>
    PointerSearchResult FindPointersTo(
        IReadOnlyCollection<nint> values,
        MemoryScope scope,
        int maximum = 64,
        long maximumBytes = DefaultMaximumSearchBytes);

    /// <summary>
    /// The addresses holding a pointer <i>into</i> a block, in one pass.
    /// </summary>
    /// <param name="start">The block's first byte.</param>
    /// <param name="length">How many bytes the block spans.</param>
    /// <param name="scope">Which regions to search.</param>
    /// <param name="maximum">How many hits to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to read before stopping, for a bounded search.</param>
    /// <remarks>
    /// Asking who holds a block's base only works when the caller guessed the owner's offset; a range finds any pointer into
    /// the block, and each hit's value says which byte it aims at.
    /// </remarks>
    PointerSearchResult FindPointersInto(
        nint start,
        long length,
        MemoryScope scope,
        int maximum = 64,
        long maximumBytes = DefaultMaximumSearchBytes);

    /// <summary>
    /// Finds the structures that carry <paramref name="parent"/> in a field, and the offset they carry it at.
    /// </summary>
    /// <param name="parent">The address the child structures refer back to.</param>
    /// <param name="backOffset">The offset to look for the parent at, or <c>null</c> to try every offset.</param>
    /// <param name="span">How many bytes of each candidate child to search.</param>
    /// <param name="scope">Which regions to search.</param>
    /// <param name="maximum">How many children to collect before stopping.</param>
    /// <param name="maximumBytes">How many bytes to read before stopping, for a bounded search.</param>
    /// <remarks>
    /// The inverse of following a pointer, for when the target's layout changed and the edge offset is unknown. The next
    /// read begins <c>span</c> bytes before the previous one ended, and a hit is reported only when its whole span lies in
    /// the current read, so a straddling match is neither missed nor doubled.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The span is negative, or so large that it does not fit inside one chunk; a candidate structure that
    /// big is a caller error, and the chunk plan refuses it rather than scanning without overlap.
    /// </exception>
    ChildSearchResult FindChild(
        nint parent,
        int? backOffset,
        int span,
        MemoryScope scope,
        int maximum = 64,
        long maximumBytes = DefaultMaximumSearchBytes);

    /// <summary>
    /// Whether an address is in a committed, readable region — the check a candidate structure's pointers
    /// have to pass before anything is read through them.
    /// </summary>
    /// <remarks>
    /// A canonical, plausible address can still be in <c>MEM_FREE</c>/<c>PAGE_NOACCESS</c> memory.
    /// </remarks>
    bool IsMapped(nint address);

    /// <summary>
    /// Reads one region through the kernel, turning a failed chunk into a report rather than a throw.
    /// </summary>
    /// <remarks>
    /// A committed region can hold unreadable pages; <c>ChunkedScan</c> counts them so "not found" can be told from "never
    /// looked".
    /// </remarks>
    ChunkReader ChunksOf(MemoryRegion region);
}
