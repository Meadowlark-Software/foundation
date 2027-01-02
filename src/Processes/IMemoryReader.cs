using System.Buffers;

namespace Meadowlark.Foundation.Processes;

/// <summary>Provides methods that read and search another process's memory.</summary>
/// <remarks>
/// A read either returns every byte it asked for or throws <see cref="MemoryReadException"/>; it never fills a gap with
/// zeros. Disposing the reader releases the process handle it owns.
/// </remarks>
public interface IMemoryReader : IDisposable
{
    /// <summary>Represents the default number of bytes one search may read before it stops, 16 GiB.</summary>
    /// <remarks>A search result's <c>StoppedAtBudget</c> indicates whether the regions held more than the limit.</remarks>
    const long DefaultMaximumSearchBytes = 16L << 30;

    /// <summary>Gets the module image that addresses in exception messages are named relative to.</summary>
    ModuleImage Module { get; }

    /// <summary>Gets the number of bytes a search reads at a time.</summary>
    int ChunkSize { get; }

    /// <summary>Gets the number of workers a search divides the regions between, which is at least 1.</summary>
    int Parallelism { get; }

    /// <summary>Gets the pool of chunk buffers a search reads into, sized for <see cref="ChunkSize"/> and <see cref="Parallelism"/>.</summary>
    /// <remarks>A caller with its own search loop can rent from it. Each reader has its own pool.</remarks>
    ArrayPool<byte> BufferPool { get; }

    /// <summary>Reads an unmanaged value in one read.</summary>
    /// <typeparam name="T">The type of value to read.</typeparam>
    /// <param name="address">The address to read from.</param>
    /// <returns>The value read.</returns>
    /// <exception cref="MemoryReadException">
    /// <paramref name="address"/> is not a valid address, its region is not readable, or fewer bytes were read than
    /// requested.
    /// </exception>
    T Read<T>(nint address)
        where T : unmanaged;

    /// <summary>Reads bytes to fill a buffer.</summary>
    /// <param name="address">The address to read from.</param>
    /// <param name="destination">The buffer to fill.</param>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is empty.</exception>
    /// <exception cref="MemoryReadException">The range is not readable, or was not read completely.</exception>
    void Read(nint address, Span<byte> destination);

    /// <summary>Reads a number of bytes.</summary>
    /// <param name="address">The address to read from.</param>
    /// <param name="count">The number of bytes to read.</param>
    /// <returns>Exactly <paramref name="count"/> bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is not positive.</exception>
    /// <exception cref="MemoryReadException">Part of the range could not be read.</exception>
    byte[] ReadBytes(nint address, int count);

    // These members call Read<T> and EnsurePointer so that a recording and its replay match on what was read, not on the
    // member the caller used.
    /// <summary>Reads a byte.</summary>
    /// <param name="address">The address to read from.</param>
    /// <returns>The byte read.</returns>
    /// <exception cref="MemoryReadException"><paramref name="address"/> is not readable.</exception>
    byte ReadByte(nint address) => Read<byte>(address);

    /// <summary>Reads a 16-bit unsigned integer.</summary>
    /// <param name="address">The address to read from.</param>
    /// <returns>The integer read.</returns>
    /// <exception cref="MemoryReadException"><paramref name="address"/> is not readable.</exception>
    ushort ReadUInt16(nint address) => Read<ushort>(address);

    /// <summary>Reads a 32-bit unsigned integer.</summary>
    /// <param name="address">The address to read from.</param>
    /// <returns>The integer read.</returns>
    /// <exception cref="MemoryReadException"><paramref name="address"/> is not readable.</exception>
    uint ReadUInt32(nint address) => Read<uint>(address);

    /// <summary>Reads a 32-bit signed integer.</summary>
    /// <param name="address">The address to read from.</param>
    /// <returns>The integer read.</returns>
    /// <exception cref="MemoryReadException"><paramref name="address"/> is not readable.</exception>
    int ReadInt32(nint address) => Read<int>(address);

    /// <summary>Reads a pointer without checking that it could be an address.</summary>
    /// <param name="address">The address to read from.</param>
    /// <returns>The pointer read.</returns>
    /// <exception cref="MemoryReadException"><paramref name="address"/> is not readable.</exception>
    /// <remarks>
    /// Use it where zero is meaningful, such as at the end of a linked list: check for zero, then check the pointer with
    /// <see cref="IMemoryReader.EnsurePointer"/>.
    /// </remarks>
    nint ReadRawPointer(nint address) => Read<nint>(address);

    /// <summary>Reads a pointer and checks that it could be an address.</summary>
    /// <param name="address">The address to read from.</param>
    /// <returns>The pointer read.</returns>
    /// <exception cref="MemoryReadException"><paramref name="address"/> is not readable, or the value read cannot be an address.</exception>
    nint ReadPointer(nint address) => EnsurePointer(Read<nint>(address), $"the pointer at {Module.Describe(address)}");

    /// <summary>Checks that a value read as a pointer could be an address.</summary>
    /// <param name="value">The value to check.</param>
    /// <param name="what">A description of what the value is, used in the exception message.</param>
    /// <returns><paramref name="value"/>.</returns>
    /// <exception cref="MemoryReadException"><paramref name="value"/> cannot be an address.</exception>
    /// <remarks>Use it on a pointer taken from a value already read, such as a field of a struct, to avoid a second read.</remarks>
    nint EnsurePointer(nint value, string what);

    /// <summary>Gets the region that contains an address.</summary>
    /// <param name="address">The address to locate.</param>
    /// <returns>The region that contains <paramref name="address"/>, readable or not.</returns>
    /// <exception cref="MemoryReadException"><paramref name="address"/> is not a valid address, or no region contains it.</exception>
    MemoryRegion Query(nint address);

    /// <summary>Describes a region in the platform's own terms, such as its state and protection, for a diagnostic.</summary>
    /// <param name="region">A region this reader returned.</param>
    /// <returns>The description.</returns>
    /// <exception cref="MemoryReadException">The region's address is not a valid address, or no region contains it.</exception>
    string Describe(MemoryRegion region);

    /// <summary>Enumerates every committed, readable region of the requested kinds, in address order.</summary>
    /// <param name="scope">The kinds of region to return.</param>
    /// <param name="maximum">The number of regions to walk before stopping.</param>
    /// <returns>The regions.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is not positive.</exception>
    /// <remarks>Free and unreadable regions are skipped and do not end the walk.</remarks>
    IEnumerable<MemoryRegion> Regions(MemoryScope scope, int maximum = 200_000);

    /// <summary>Finds the first addresses that hold a byte sequence.</summary>
    /// <param name="needle">The bytes to search for.</param>
    /// <param name="scope">The kinds of region to search.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping.</param>
    /// <returns>The addresses, in address order, and the counts of the search.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> or <paramref name="maximumBytes"/> is not positive.</exception>
    /// <exception cref="ArgumentException"><paramref name="needle"/> is empty.</exception>
    SearchResult<nint> FindBytes(
        ReadOnlySpan<byte> needle,
        MemoryScope scope,
        int maximum = 8,
        long maximumBytes = DefaultMaximumSearchBytes);

    /// <summary>Finds the 8-byte-aligned pointers to any of a set of addresses, in one pass.</summary>
    /// <param name="values">The addresses to search for pointers to.</param>
    /// <param name="scope">The kinds of region to search.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping.</param>
    /// <returns>The pointers, in address order, and the counts of the search.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> or <paramref name="maximumBytes"/> is not positive.</exception>
    /// <exception cref="ArgumentException"><paramref name="values"/> is empty.</exception>
    SearchResult<PointerHit> FindPointersTo(
        IReadOnlyCollection<nint> values,
        MemoryScope scope,
        int maximum = 64,
        long maximumBytes = DefaultMaximumSearchBytes);

    /// <summary>Finds the 8-byte-aligned pointers to any byte of a block, in one pass.</summary>
    /// <param name="start">The address of the block's first byte.</param>
    /// <param name="length">The number of bytes in the block.</param>
    /// <param name="scope">The kinds of region to search.</param>
    /// <param name="maximum">The number of hits to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping.</param>
    /// <returns>The pointers, in address order, and the counts of the search.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="length"/>, <paramref name="maximum"/>, or <paramref name="maximumBytes"/> is not positive.
    /// </exception>
    /// <remarks>Each hit's <see cref="PointerHit.Target"/> is the byte of the block it points to.</remarks>
    SearchResult<PointerHit> FindPointersInto(
        nint start,
        long length,
        MemoryScope scope,
        int maximum = 64,
        long maximumBytes = DefaultMaximumSearchBytes);

    /// <summary>Finds the structures that hold a pointer to <paramref name="parent"/>, and the offset of that pointer.</summary>
    /// <param name="parent">The address the child structures point to.</param>
    /// <param name="backOffset">The offset of the pointer in each child, or <see langword="null"/> to try every 8-byte-aligned offset.</param>
    /// <param name="span">The number of bytes of each candidate child to search.</param>
    /// <param name="scope">The kinds of region to search.</param>
    /// <param name="maximum">The number of children to collect before stopping.</param>
    /// <param name="maximumBytes">The number of bytes to read before stopping.</param>
    /// <returns>The candidate children, in address order, and the counts of the search.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="span"/> is negative or not less than <see cref="ChunkSize"/>, or <paramref name="maximum"/> or
    /// <paramref name="maximumBytes"/> is not positive.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> cannot be an address.</exception>
    /// <remarks>Use it to find a structure's children when the offset of the pointer to them is unknown.</remarks>
    SearchResult<ChildHit> FindChild(
        nint parent,
        int? backOffset,
        int span,
        MemoryScope scope,
        int maximum = 64,
        long maximumBytes = DefaultMaximumSearchBytes);

    /// <summary>Determines whether an address is in a committed, readable region.</summary>
    /// <param name="address">The address to check.</param>
    /// <returns><see langword="true"/> if <paramref name="address"/> is in a committed, readable region; otherwise, <see langword="false"/>.</returns>
    /// <remarks>
    /// An address that passes <see cref="AddressValidation"/> can still be in free or inaccessible memory, so check a
    /// candidate structure's pointers with this method before reading through them.
    /// </remarks>
    bool IsMapped(nint address);

    /// <summary>Gets a method that reads chunks of a region.</summary>
    /// <param name="region">The region to read.</param>
    /// <returns>A method that reads one chunk of <paramref name="region"/> and returns <see langword="false"/> if it cannot.</returns>
    /// <remarks>
    /// A committed region can hold unreadable pages. <see cref="ChunkedScan"/> skips and counts the chunks that contain
    /// them.
    /// </remarks>
    ChunkReader ChunksOf(MemoryRegion region);
}
