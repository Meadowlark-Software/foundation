namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>The chunk arithmetic that keeps a search from missing a match at a chunk boundary.</summary>
/// <remarks>The failure guarded, a search reporting "not there" for something that is, is silent.</remarks>
public sealed class ChunkPlanTests
{
    [Theory]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(16)]
    public void ForNeedleOverlapsByOneLessThanTheNeedle(int needleLength)
    {
        // A needle of n bytes needs n-1 bytes of overlap: with less, a needle at the very end of one
        // chunk is in neither that chunk nor the next one whole.
        var plan = ChunkPlan.ForNeedle(1024, 64, needleLength);

        Assert.Equal(needleLength - 1, plan.Overlap);
        Assert.Equal(64 - (needleLength - 1), plan.Stride);
    }

    [Fact]
    public void ForSpanOverlapsByTheWholeSpan()
    {
        // A child whose back-pointer sits just past a boundary can start before it, so the overlap is
        // the span rather than one byte less than it.
        var plan = ChunkPlan.ForSpan(8192, 4096, 0x860);

        Assert.Equal(0x860, plan.Overlap);
        Assert.Equal(4096 - 0x860, plan.Stride);
    }

    [Theory]
    [InlineData(1000L, 64, 7)]
    [InlineData(1000L, 64, 0)]
    [InlineData(1000L, 64, 60)]
    [InlineData(4096L, 512, 100)]
    [InlineData(100L, 1000, 10)]
    [InlineData(0L, 64, 0)]
    public void AChunkPlanOwnsEveryByteOfTheRegionExactlyOnce(long length, int chunkSize, int overlap)
    {
        // Ownership is the chunk's leading Stride bytes, the part no earlier chunk covers. Those parts
        // must tile the region — no gap (a byte nobody reports) and no overlap (a byte reported twice).
        var plan = ChunkPlan.For(length, chunkSize, overlap);
        var cursor = 0L;

        foreach (var span in plan.Spans)
        {
            Assert.Equal(cursor, span.Offset);
            cursor = Math.Min(span.Offset + plan.Stride, length);
        }

        Assert.Equal(length, cursor);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(16)]
    public void EveryNeedlePositionIsWholeInAtLeastOneChunk(int needleLength)
    {
        const long Length = 500;
        const int ChunkSize = 64;
        var plan = ChunkPlan.ForNeedle(Length, ChunkSize, needleLength);

        for (var position = 0L; position + needleLength <= Length; position++)
        {
            var whole = plan.Spans.Any(span =>
                position >= span.Offset && position + needleLength <= span.Offset + span.Count);

            Assert.True(whole, $"A {needleLength}-byte needle at {position} is in no chunk whole.");
        }
    }

    [Theory]
    [InlineData(0x40)]
    [InlineData(0x860)]
    public void AChildStartBeforeAChunkBoundaryIsVouchedForByAChunkThatHoldsItsPointer(int span)
    {
        // A back-pointer just past a boundary belongs to a child that starts before it, so without overlap the chunk that
        // owns the start never sees the pointer.
        const long Length = 8192;
        const int ChunkSize = 4096;
        var plan = ChunkPlan.ForSpan(Length, ChunkSize, span);

        for (var pointer = 0L; pointer + sizeof(long) <= Length; pointer += sizeof(long))
        {
            foreach (var backOffset in ChildSearch.Offsets(span))
            {
                var start = pointer - backOffset;

                if (start < 0 || start + span > Length)
                {
                    continue;
                }

                var vouched = plan.Spans.Any(candidate =>
                    candidate.Offset <= start &&
                    start + span <= candidate.Offset + candidate.Count &&
                    candidate.Offset <= pointer &&
                    pointer + sizeof(long) <= candidate.Offset + candidate.Count &&
                    plan.Owns(start - candidate.Offset));

                Assert.True(
                    vouched,
                    $"A child at {start} (back-pointer at {pointer}, +0x{backOffset:X}) is owned by no " +
                    "chunk that also holds its back-pointer whole.");
            }
        }
    }

    [Fact]
    public void TheLastChunkEndsExactlyAtTheRegionEnd()
    {
        var plan = ChunkPlan.For(1000, 64, 7);
        var last = plan.Spans[^1];

        Assert.Equal(1000, last.Offset + last.Count);
    }

    [Fact]
    public void ARegionShorterThanAChunkIsASingleChunk()
    {
        var plan = ChunkPlan.For(10, 64, 7);

        Assert.Single(plan.Spans);
        Assert.Equal(0, plan.Spans[0].Offset);
        Assert.Equal(10, plan.Spans[0].Count);
    }

    [Fact]
    public void AnEmptyRegionHasNoChunks()
    {
        Assert.Empty(ChunkPlan.For(0, 64, 0).Spans);
        Assert.Empty(ChunkPlan.ForNeedle(0, 64, 4).Spans);
    }

    [Theory]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(int.MaxValue)]
    public void AnOverlapThatDoesNotAdvanceTheScanIsRefused(int overlap)
    {
        // A stride of zero or less would never reach the region's end; refusing names the values
        // rather than looping forever.
        Assert.Throws<ArgumentOutOfRangeException>(() => ChunkPlan.For(1024, 64, overlap));
    }

    [Fact]
    public void ANegativeLengthOrChunkSizeOrOverlapIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ChunkPlan.For(-1, 64, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChunkPlan.For(1024, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChunkPlan.For(1024, 64, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChunkPlan.ForSpan(1024, 64, -1));
    }

    [Fact]
    public void ForNeedleOfZeroLengthIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ChunkPlan.ForNeedle(1024, 64, 0));
    }
}
