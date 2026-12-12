using System.Buffers;
using System.Buffers.Binary;
using NSubstitute;

namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>The searches every reader runs over its regions, against a reader that is nothing but byte arrays.</summary>
public sealed class RegionSearchTests
{
    private const long Base = 0x10_0000;
    private const long Stride = 0x1000;
    private static readonly nint Target = unchecked((nint)0x7FF6_0000_1000L);
    private static readonly nint Parent = unchecked((nint)0x7FF6_0000_2000L);

    [Fact]
    public void HitsFromSeveralWorkersComeBackInAddressOrder()
    {
        var reader = ReaderOver(parallelism: 4, chunkSize: 64, RegionsWithNeedleAt(4, offset: 8));

        var result = RegionSearch.FindBytes(reader, Needle, MemoryScope.Searchable, maximum: 16, maximumBytes: 1 << 20);

        Assert.Equal([.. Enumerable.Range(0, 4).Select(index => (nint)(Base + (index * Stride) + 8))], result.Hits);
        Assert.Equal(4, result.RegionsScanned);
        Assert.False(result.StoppedAtBudget);
    }

    [Fact]
    public void AHitCapKeepsTheLowestAddressesWhateverWorkerFoundThem()
    {
        var reader = ReaderOver(parallelism: 4, chunkSize: 64, RegionsWithNeedleAt(4, offset: 8));

        var result = RegionSearch.FindBytes(reader, Needle, MemoryScope.Searchable, maximum: 2, maximumBytes: 1 << 20);

        Assert.Equal([(nint)(Base + 8), (nint)(Base + Stride + 8)], result.Hits);
    }

    [Fact]
    public void ANeedleStraddlingAChunkBoundaryIsFound()
    {
        // The needle spans bytes 14..17 of a region read in 16-byte chunks, so it lies whole in neither the first
        // chunk nor the second unless the plan overlaps them.
        var reader = ReaderOver(parallelism: 1, chunkSize: 16, RegionsWithNeedleAt(1, offset: 14));

        var result = RegionSearch.FindBytes(reader, Needle, MemoryScope.Searchable, maximum: 8, maximumBytes: 1 << 20);

        Assert.Equal([(nint)(Base + 14)], result.Hits);
    }

    [Fact]
    public void ABudgetSmallerThanTheRegionsIsReportedAsStopped()
    {
        var reader = ReaderOver(parallelism: 2, chunkSize: 64, RegionsWithNeedleAt(4, offset: 8));

        var result = RegionSearch.FindBytes(reader, Needle, MemoryScope.Searchable, maximum: 8, maximumBytes: 128);

        Assert.True(result.StoppedAtBudget);
        Assert.True(result.BytesScanned <= 128);
    }

    [Fact]
    public void APointerSearchReportsWhereEachPointerSitsAndWhatItHolds()
    {
        var bytes = new byte[256];
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(24), Target);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(200), Target + 0x40);
        var reader = ReaderOver(parallelism: 1, chunkSize: 64, [bytes]);

        var to = RegionSearch.FindPointersTo(reader, [Target], MemoryScope.Searchable, maximum: 8, maximumBytes: 1 << 20);
        var into = RegionSearch.FindPointersInto(
            reader, Target, 0x100, MemoryScope.Searchable, maximum: 8, maximumBytes: 1 << 20);

        Assert.Equal([new PointerHit((nint)(Base + 24), Target)], to.Hits);
        Assert.Equal(
            [new PointerHit((nint)(Base + 24), Target), new PointerHit((nint)(Base + 200), Target + 0x40)],
            into.Hits);
    }

    [Fact]
    public void AChildSearchReportsTheChildAndTheOffsetItHoldsItsParentAt()
    {
        var bytes = new byte[256];
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(64 + 16), Parent);
        var reader = ReaderOver(parallelism: 1, chunkSize: 128, [bytes]);

        var result = RegionSearch.FindChild(
            reader, Parent, backOffset: 16, span: 32, MemoryScope.Searchable, maximum: 8, maximumBytes: 1 << 20);

        Assert.Equal([new ChildHit((nint)(Base + 64), 16)], result.Hits);
    }

    [Fact]
    public void AChildSpanWiderThanAChunkIsRefusedBeforeTheRegionWalk()
    {
        var reader = ReaderOver(parallelism: 1, chunkSize: 64, RegionsWithNeedleAt(1, offset: 0));

        Assert.Throws<ArgumentOutOfRangeException>(() => RegionSearch.FindChild(
            reader, Parent, backOffset: null, span: 64, MemoryScope.Searchable, maximum: 8, maximumBytes: 1 << 20));

        reader.DidNotReceive().Regions(Arg.Any<MemoryScope>(), Arg.Any<int>());
    }

    private static readonly byte[] Needle = [0xDE, 0xAD, 0xBE, 0xEF];

    private static byte[][] RegionsWithNeedleAt(int count, int offset) =>
        [.. Enumerable.Range(0, count).Select(_ =>
        {
            var bytes = new byte[256];
            Needle.CopyTo(bytes.AsSpan(offset));
            return bytes;
        })];

    /// <summary>A reader whose regions are the given arrays, one every <see cref="Stride"/> bytes from <see cref="Base"/>.</summary>
    private static IMemoryReader ReaderOver(int parallelism, int chunkSize, byte[][] contents)
    {
        var regions = contents
            .Select((bytes, index) => new MemoryRegion(
                BaseAddress: (nint)(Base + (index * Stride)),
                Size: (nuint)bytes.Length,
                IsReadable: true,
                Origin: MemoryOrigin.Private))
            .ToList();

        var reader = Substitute.For<IMemoryReader>();
        reader.Parallelism.Returns(parallelism);
        reader.ChunkSize.Returns(chunkSize);
        reader.BufferPool.Returns(ArrayPool<byte>.Create(chunkSize, parallelism));
        reader.Regions(Arg.Any<MemoryScope>(), Arg.Any<int>()).Returns(regions);
        reader.ChunksOf(Arg.Any<MemoryRegion>()).Returns(call =>
        {
            var bytes = contents[regions.IndexOf(call.Arg<MemoryRegion>())];

            return new ChunkReader((offset, destination) =>
            {
                bytes.AsSpan((int)offset, destination.Length).CopyTo(destination);
                return true;
            });
        });

        return reader;
    }
}
