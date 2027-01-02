using System.Buffers;

namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>Represents a reader of a module's image whose regions and reads a test supplies.</summary>
/// <remarks>It is written by hand because a substitute cannot fill the <see cref="Span{T}"/> that a read is given.</remarks>
internal sealed class ImageReader(ModuleImage module, Func<nint, MemoryRegion> query, Func<nint, int, byte[]> read) : IMemoryReader
{
    public ModuleImage Module => module;

    public int ChunkSize => throw new NotSupportedException();

    public int Parallelism => throw new NotSupportedException();

    public ArrayPool<byte> BufferPool => throw new NotSupportedException();

    public MemoryRegion Query(nint address) => query(address);

    public void Read(nint address, Span<byte> destination) => read(address, destination.Length).CopyTo(destination);

    public byte[] ReadBytes(nint address, int count) => read(address, count);

    public T Read<T>(nint address)
        where T : unmanaged => throw new NotSupportedException();

    public nint EnsurePointer(nint value, string what) => throw new NotSupportedException();

    public string Describe(MemoryRegion region) => throw new NotSupportedException();

    public void Dispose()
    {
    }

    public IEnumerable<MemoryRegion> Regions(MemoryScope scope, int maximum) => throw new NotSupportedException();

    public SearchResult<nint> FindBytes(ReadOnlySpan<byte> needle, MemoryScope scope, int maximum, long maximumBytes) => throw new NotSupportedException();

    public SearchResult<PointerHit> FindPointersTo(IReadOnlyCollection<nint> values, MemoryScope scope, int maximum, long maximumBytes) => throw new NotSupportedException();

    public SearchResult<PointerHit> FindPointersInto(nint start, long length, MemoryScope scope, int maximum, long maximumBytes) => throw new NotSupportedException();

    public SearchResult<ChildHit> FindChild(nint parent, int? backOffset, int span, MemoryScope scope, int maximum, long maximumBytes) => throw new NotSupportedException();

    public bool IsMapped(nint address) => throw new NotSupportedException();

    public ChunkReader ChunksOf(MemoryRegion region) => throw new NotSupportedException();
}
