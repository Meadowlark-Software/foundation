using System.Buffers.Binary;

namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>
/// The generic half of the reader's searches: finding a needle, a value or a back-pointer span in a region read as
/// overlapping chunks, and reporting each exactly once.
/// </summary>
/// <remarks>
/// A match at a chunk boundary is found or lost by the chunking rule, and the live symptom is a search that reports
/// "not there".
/// </remarks>
public sealed class ChunkedScanTests
{
    private const long Parent = 0x000001F9C9425500;

    [Fact]
    public void FindSequenceFindsANeedleThatStraddlesAChunkBoundary()
    {
        // The needle at 62 straddles the first chunk's end at 64, so without overlap it is whole in neither.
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
        // An overlap larger than the needle makes the same match visible to two chunks; ownership is what
        // stops it being reported twice.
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
        // A one-byte overlap cannot keep a four-byte needle whole across a boundary, so the plan is
        // refused rather than silently missing matches.
        var plan = ChunkPlan.For(256, 64, overlap: 1);

        Assert.Throws<ArgumentException>(() =>
            ChunkedScan.FindSequence(plan, Reader(new byte[256]), [1, 2, 3, 4], maximum: 8));
    }

    [Fact]
    public void FindSequenceHandsTheReaderADestinationThatIsExactlyTheChunk()
    {
        // The destination is the chunk's length: a short buffer would silently shrink the searched window.
        var region = new byte[256];
        var plan = ChunkPlan.For(region.Length, chunkSize: 64, overlap: 8);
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
        // The chunk starts are not eight-byte aligned here (the overlap makes the stride 57), so a scan
        // stepping from the region's own offset zero would check addresses off every real pointer.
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
        // Every qword pointing anywhere inside the half-open interval [start, start+length) is a hit; an
        // inclusive end would report a pointer into the allocation that abuts this one as this block's owner.
        var region = new byte[512];
        const long Start = Parent;
        const long Length = 0x2000;   // big enough to hold the +0xF20 field, as the real block was

        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(16, 8), Start);              // the block's base
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(64, 8), Start + 0xF20);      // a field inside it
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(128, 8), Start + Length);    // one past the end
        BinaryPrimitives.WriteInt64LittleEndian(region.AsSpan(200, 8), Start - 8);         // one before it

        var plan = ChunkPlan.ForNeedle(region.Length, 64, sizeof(long));
        var result = ChunkedScan.FindValuesInRange(plan, Reader(region), Start, Length, maximum: 8);

        Assert.Equal([16L, 64L], result.Hits.Select(hit => hit.Offset));
        Assert.Equal([Start, Start + 0xF20], result.Hits.Select(hit => hit.Value));
    }

    [Fact]
    public void FindValuesInRangeRefusesAnEmptyBlock()
    {
        // A zero-length block matches nothing, and a search that reads the whole address space to find nothing
        // is worse than a refusal: it looks like evidence.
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
        // One pass answers for every value in the set, not one pass per value.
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
        // The pointer sits at 72, past the boundary at 64, while the child carrying it at +16 starts at 56:
        // the chunk that owns the start is the one holding the pointer, which is only true because the
        // overlap is the span.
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
    public void FindChildrenDoesNotReportTheSameChildTwice()
    {
        // The pointer at 56 is inside chunk 0's overlap tail, so both chunks can see it; only the chunk that
        // owns the start may report the child.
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
        // The pointer is in the region's last eight bytes, so no child span can follow it: a start reported
        // from partial data is a structure whose bytes were never read.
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

    /// <summary>A chunk reader over a synthetic region, with holes where asked.</summary>
    /// <remarks>
    /// A chunk that runs past the region's end is a hole rather than a throw, which is what the kernel does:
    /// the last planned chunk is short and the overlap makes the next chunk start earlier still, so a double
    /// that assumed every request fit would throw on the case a caller most often meets.
    /// </remarks>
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
