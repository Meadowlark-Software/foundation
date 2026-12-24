using System.Buffers.Binary;

namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>
/// Tests that the searches for a needle, a value, and a child find each match in overlapping chunks and report it once.
/// </summary>
public sealed class ChunkedScanTests
{
    private const long Parent = 0x000001F9C9425500;

    [Fact]
    public void FindSequenceFindsANeedleThatStraddlesAChunkBoundary()
    {
        // The needle at 62 crosses the first chunk's end at 64, so without overlap neither chunk would hold all of it.
        const int ChunkSize = 64;
        var region = new byte[256];
        var needle = new byte[] { 0xAA, 0xBB, 0xCC, 0xDD, 0xEE };
        needle.CopyTo(region, 62);

        var plan = ChunkPlan.ForNeedle(region.Length, ChunkSize, needle.Length);
        var result = ChunkedScan.FindSequence(plan, Reader(region), needle, maximum: 8);

        Assert.Equal([62L], result.Offsets);
    }

    [Fact]
    public void FindSequenceReportsAMatchInTheOverlapOnlyOnce()
    {
        // The overlap is larger than the needle, so two chunks hold the match, and only the one that owns it reports it.
        var region = new byte[200];
        var needle = new byte[] { 1, 2, 3, 4 };
        needle.CopyTo(region, 50);

        var plan = ChunkPlan.For(region.Length, 64, 30);
        var result = ChunkedScan.FindSequence(plan, Reader(region), needle, maximum: 8);

        Assert.Equal([50L], result.Offsets);
    }

    [Fact]
    public void FindSequenceStopsAtTheHitCap()
    {
        var region = new byte[300];
        var needle = new byte[] { 0x11, 0x22, 0x33, 0x44 };

        for (var position = 0; position + needle.Length <= region.Length; position += 10)
        {
            needle.CopyTo(region, position);
        }

        var plan = ChunkPlan.ForNeedle(region.Length, 64, needle.Length);
        var result = ChunkedScan.FindSequence(plan, Reader(region), needle, maximum: 3);

        Assert.Equal(3, result.Offsets.Count);
    }

    [Fact]
    public void FindSequenceStopsAtTheByteCap()
    {
        var region = new byte[256];
        var needle = new byte[] { 1, 2, 3, 4 };
        needle.CopyTo(region, 200);

        var plan = ChunkPlan.ForNeedle(region.Length, 64, needle.Length);
        var result = ChunkedScan.FindSequence(plan, Reader(region), needle, maximum: 8, maximumBytes: 64);

        Assert.Empty(result.Offsets);
        Assert.Equal(64, result.BytesScanned);
        Assert.Equal(1, result.ChunksRead);
    }

    [Fact]
    public void FindSequenceSkipsAChunkItCouldNotReadAndSaysSo()
    {
        var region = new byte[256];
        var needle = new byte[] { 1, 2, 3, 4 };
        needle.CopyTo(region, 130);

        var plan = ChunkPlan.ForNeedle(region.Length, 64, needle.Length);
        var result = ChunkedScan.FindSequence(
            plan,
            Reader(region, readable: offset => offset != 0),
            needle,
            maximum: 8);

        Assert.Equal([130L], result.Offsets);
        Assert.Equal(1, result.ChunksUnreadable);
    }

    [Fact]
    public void FindSequenceRefusesAPlanWhoseOverlapCannotHoldTheNeedle()
    {
        // With a one-byte overlap, the search would miss a four-byte needle that crosses a boundary.
        var plan = ChunkPlan.For(256, 64, overlap: 1);

        Assert.Throws<ArgumentException>(() =>
            ChunkedScan.FindSequence(plan, Reader(new byte[256]), [1, 2, 3, 4], maximum: 8));
    }

    [Fact]
    public void FindSequenceHandsTheReaderADestinationThatIsExactlyTheChunk()
    {
        // A shorter destination would leave part of the chunk unsearched without an error.
        var plan = ChunkPlan.For(256, chunkSize: 64, overlap: 8);
        var seen = new List<(long Offset, int Length)>();

        bool Read(long offset, Span<byte> destination)
        {
            seen.Add((offset, destination.Length));
            return false;
        }

        ChunkedScan.FindSequence(plan, Read, [1, 2, 3, 4], maximum: 8);

        Assert.Equal(plan.Spans.Select(span => (span.Offset, span.Count)), seen);
    }

    [Fact]
    public void FindValuesFindsEveryAlignedPointerExactlyOnce()
    {
        // The stride is 57, so most chunk starts are not 8-byte aligned, and a scan that stepped from them would miss
        // aligned pointers.
        var region = new byte[512];
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(64, 8), Parent);
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(496, 8), Parent);

        var plan = ChunkPlan.ForNeedle(region.Length, 64, sizeof(long));
        var result = ChunkedScan.FindValues(plan, Reader(region), new HashSet<long> { Parent }, maximum: 8);

        Assert.Equal([64L, 496L], result.Hits.Select(hit => hit.Offset));
    }

    [Fact]
    public void FindValuesIgnoresAValueAtAnUnalignedOffset()
    {
        var region = new byte[128];
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(65, 8), Parent);

        var plan = ChunkPlan.ForNeedle(region.Length, 64, sizeof(long));
        var result = ChunkedScan.FindValues(plan, Reader(region), new HashSet<long> { Parent }, maximum: 8);

        Assert.Empty(result.Hits);
    }

    [Fact]
    public void FindValuesInRangeFindsPointersIntoTheBlockAndNotTheOnesOutsideIt()
    {
        // The interval [start, start+length) is half-open because its end can be the start of an adjacent allocation.
        var region = new byte[512];
        const long Start = Parent;
        const long Length = 0x2000;   // holds the +0xF20 field

        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(16, 8), Start);              // the block's base
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(64, 8), Start + 0xF20);      // a field inside it
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(128, 8), Start + Length);    // one past the end
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(200, 8), Start - 8);         // one before it

        var plan = ChunkPlan.ForNeedle(region.Length, 64, sizeof(long));
        var result = ChunkedScan.FindValuesInRange(plan, Reader(region), Start, Length, maximum: 8);

        Assert.Equal([16L, 64L], result.Hits.Select(hit => hit.Offset));
        Assert.Equal([Start, Start + 0xF20], result.Hits.Select(hit => hit.Value));
    }

    [Theory]
    [InlineData(64, 7)]
    [InlineData(64, 8)]
    [InlineData(61, 9)]
    public void EveryValueSearchFindsWhatTestingEachAlignedWordFinds(int chunkSize, int overlap)
    {
        const int Seed = 37;
        const long Lowest = -3;
        const int Distinct = 12;

        // Values on both sides of zero, close enough together that many are inside the interval but not in the set.
        var random = new Random(Seed);
        var region = new byte[4_096 + 5];
        var words = new List<ValueOffset>();

        for (var offset = 0; offset + sizeof(long) <= region.Length; offset += sizeof(long))
        {
            var value = Lowest + random.Next(Distinct);
            BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(offset), value);
            words.Add(new ValueOffset(offset, value));
        }

        var plan = ChunkPlan.For(region.Length, chunkSize, overlap);
        long[] wanted = [-2, 1, 6];

        Assert.Equal(
            words.Where(word => wanted.Contains(word.Value)),
            ChunkedScan.FindValues(plan, Reader(region), wanted, int.MaxValue).Hits);
        Assert.Equal(
            words.Where(word => word.Value == 1),
            ChunkedScan.FindValue(plan, Reader(region), 1, int.MaxValue).Hits);
        Assert.Equal(
            words.Where(word => word.Value is >= -1 and < 4),
            ChunkedScan.FindValuesInRange(plan, Reader(region), start: -1, length: 5, int.MaxValue).Hits);
    }

    [Fact]
    public void FindValuesInRangeFindsNothingInABlockThatRunsPastTheHighestValue()
    {
        var region = new byte[256];
        var plan = ChunkPlan.ForNeedle(region.Length, 64, sizeof(long));

        Assert.Empty(ChunkedScan.FindValuesInRange(plan, Reader(region), long.MaxValue, length: 2, maximum: 8).Hits);
    }

    [Fact]
    public void FindValuesInRangeRefusesAnEmptyBlock()
    {
        // A search for a zero-length block could only find nothing, which would look like evidence of absence.
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ChunkedScan.FindValuesInRange(
                ChunkPlan.ForNeedle(256, 64, sizeof(long)),
                Reader(new byte[256]),
                Parent,
                0,
                maximum: 8));
    }

    [Fact]
    public void FindValuesWithSeveralValuesFindsThemAllInOnePass()
    {
        var region = new byte[512];
        long[] values = [Parent, Parent + 0x1000, Parent + 0x2000];

        for (var index = 0; index < values.Length; index++)
        {
            BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(64 + (index * 0x80), 8), values[index]);
        }

        var plan = ChunkPlan.ForNeedle(region.Length, 64, sizeof(long));
        var result = ChunkedScan.FindValues(plan, Reader(region), new HashSet<long>(values), maximum: 8);

        Assert.Equal(
            [64L, 64 + 0x80, 64 + 0x100],
            result.Hits.Select(hit => hit.Offset));
    }

    [Fact]
    public void FindValueAnswersTheSameQuestionAsASingleValueSet()
    {
        var region = new byte[512];
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(96, 8), Parent);

        var plan = ChunkPlan.ForNeedle(region.Length, 64, sizeof(long));
        var single = ChunkedScan.FindValue(plan, Reader(region), Parent, maximum: 8);
        var set = ChunkedScan.FindValues(plan, Reader(region), new HashSet<long> { Parent }, maximum: 8);

        Assert.Equal(set.Hits, single.Hits);
    }

    [Fact]
    public void FindChildrenFindsAChildWhoseBackPointerIsJustPastABoundary()
    {
        // The child starts at 56, before the first chunk's end at 64, and its pointer is at 72, past it. Because the
        // overlap is the span, one chunk holds both.
        const int Span = 16;
        var region = new byte[256];
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(72, 8), Parent);

        var plan = ChunkPlan.ForSpan(region.Length, 64, Span);
        var result = ChunkedScan.FindChildren(
            plan,
            Reader(region),
            Parent,
            Span,
            ChildSearch.Offsets(Span),
            maximum: 32);

        Assert.Contains(result.Hits, hit => hit.Start == 56 && hit.BackOffset == 16);
    }

    [Fact]
    public void FindChildrenFindsAChildThatAChunkOwnsWhosePointerIsInTheOverlap()
    {
        // The first chunk owns the 48 bytes before its overlap: the child starts at 40, and its pointer is at 48.
        const int Span = 16;
        var region = new byte[256];
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(48, 8), Parent);

        var plan = ChunkPlan.ForSpan(region.Length, 64, Span);
        var result = ChunkedScan.FindChildren(plan, Reader(region), Parent, Span, [8], maximum: 32);

        Assert.Equal([new ChildOffset(40, 8)], result.Hits);
    }

    [Fact]
    public void FindChildrenDoesNotReportTheSameChildTwice()
    {
        // The pointer at 56 is in the overlap, so both chunks hold it, and only the one that owns the start reports the
        // child.
        const int Span = 16;
        var region = new byte[256];
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(56, 8), Parent);

        var plan = ChunkPlan.ForSpan(region.Length, 64, Span);
        var result = ChunkedScan.FindChildren(
            plan,
            Reader(region),
            Parent,
            Span,
            ChildSearch.Offsets(Span),
            maximum: 32);

        Assert.Equal(1, result.Hits.Count(hit => hit.Start == 56));
        Assert.Equal(result.Hits.Count, result.Hits.Select(hit => hit.Start).Distinct().Count());
    }

    [Fact]
    public void FindChildrenDoesNotInventAChildFromBytesItDoesNotHold()
    {
        // The pointer is in the region's last eight bytes, so a child that starts there would extend past the region.
        const int Span = 16;
        var region = new byte[256];
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(248, 8), Parent);

        var plan = ChunkPlan.ForSpan(region.Length, 64, Span);
        var result = ChunkedScan.FindChildren(
            plan,
            Reader(region),
            Parent,
            Span,
            ChildSearch.Offsets(Span),
            maximum: 32);

        Assert.DoesNotContain(result.Hits, hit => hit.Start == 248);
    }

    [Fact]
    public void FindChildrenRefusesAPlanWhoseOverlapIsSmallerThanTheSpan()
    {
        var plan = ChunkPlan.For(256, 64, overlap: 8);

        Assert.Throws<ArgumentException>(() =>
            ChunkedScan.FindChildren(plan, Reader(new byte[256]), Parent, 16, ChildSearch.Offsets(16), maximum: 8));
    }

    /// <summary>Creates a chunk reader over a region, which cannot read the chunks <paramref name="readable"/> rejects.</summary>
    /// <remarks>A chunk that runs past the region's end is unreadable, as it is to the kernel.</remarks>
    private static ChunkReader Reader(byte[] region, Func<long, bool>? readable = null) =>
        (offset, destination) =>
        {
            if (offset < 0 || offset + destination.Length > region.Length)
            {
                return false;
            }

            if (readable is not null && !readable(offset))
            {
                return false;
            }

            region.AsSpan((int)offset, destination.Length).CopyTo(destination);
            return true;
        };
}
