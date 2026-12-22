namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>Tests where a search for a parent's children places each candidate.</summary>
/// <remarks>In a live process, a start reported from bytes that were never read would cause no error.</remarks>
public sealed class ChildSearchTests
{
    [Fact]
    public void OffsetsSpanTheChildAtEveryAlignedOffsetAndIncludeItsEnd()
    {
        // The end of the span is a candidate offset too.
        Assert.Equal([0, 8, 16, 24], ChildSearch.Offsets(24));
    }

    [Fact]
    public void OffsetsOfASpanShorterThanAPointerYieldOnlyTheOffsetZero()
    {
        // The next aligned offset, 8, is past the 4-byte span.
        Assert.Equal([0], ChildSearch.Offsets(4));
    }

    [Fact]
    public void OffsetsOfANegativeSpanAreRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ChildSearch.Offsets(-1));
    }

    [Fact]
    public void StartsWithinATypicalMatchYieldsTheStartTheArtifactWouldRecord()
    {
        // The match is at 0x860, and a start above 0x780 would put the end of the 0x880-byte child past the chunk.
        var starts = ChildSearch.StartsWithin(0x1000, 0x860, 0x880, ChildSearch.Offsets(0x880)).ToList();

        Assert.Equal(241, starts.Count);
        Assert.Equal(0x780, starts[0]);
        Assert.Equal(0, starts[^1]);
    }

    [Fact]
    public void StartsWithinASpanThatRunsPastTheChunkIsNotReported()
    {
        // In a 0x1000-byte chunk, a 0x100-byte child fits at 0xF00 and ends past the chunk at 0xF08.
        var insideChunk = ChildSearch.StartsWithin(0x1000, 0xF00, 0x100, [0]).ToList();
        var pastTheEnd = ChildSearch.StartsWithin(0x1000, 0xF08, 0x100, [0]).ToList();

        Assert.Equal([0xF00], insideChunk);
        Assert.Empty(pastTheEnd);
    }

    [Fact]
    public void StartsWithinASpanThatEndsExactlyAtTheChunkIsReported()
    {
        // The child's last byte is the chunk's last byte.
        var starts = ChildSearch.StartsWithin(0x100, 0x80, 0x80, [0x80]).ToList();

        Assert.Equal([0], starts);
    }

    [Fact]
    public void StartsWithinABackPointerBeforeItsOwnStructureIsNotReported()
    {
        // Offsets past the match would start the structure before the chunk.
        var starts = ChildSearch.StartsWithin(0x1000, 0x8, 0x40, ChildSearch.Offsets(0x40)).ToList();

        Assert.Equal([8, 0], starts);
    }

    [Fact]
    public void StartsWithinAStartNearAChunkBoundaryIsClaimedByTheChunkThatHoldsItsBytes()
    {
        // Chunks overlap by the span, so both chunks hold the back-pointer, but only the first also holds every candidate
        // start before it.
        var offsets = ChildSearch.Offsets(0x40);

        var fromFirstChunk = ChildSearch.StartsWithin(0x100, 0xE0, 0x40, offsets).ToList();
        var fromSecondChunk = ChildSearch.StartsWithin(0x100, 0x20, 0x40, offsets).ToList();

        // The second chunk has only 0x20 bytes before the pointer.
        Assert.Equal([0xC0, 0xB8, 0xB0, 0xA8, 0xA0], fromFirstChunk);
        Assert.Equal([0x20, 0x18, 0x10, 0x8, 0x0], fromSecondChunk);
        Assert.DoesNotContain(0xC0, fromSecondChunk);
    }

    [Fact]
    public void StartsWithinTheArtifactsOwnOffsetIsTheOnlyOneTried()
    {
        var starts = ChildSearch.StartsWithin(0x1000, 0x860, 0x880, [0x860]).ToList();

        Assert.Equal([0], starts);
    }

    [Fact]
    public void StartsWithinANegativeOffsetIsNotTried()
    {
        // A negative offset would put the start after the match, so the pointer would be outside the structure.
        var starts = ChildSearch.StartsWithin(0x1000, 0x100, 0x200, [-8, 8]).ToList();

        Assert.Equal([0xF8], starts);
    }

    [Fact]
    public void StartsWithinAMatchOutsideTheChunkIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ChildSearch.StartsWithin(0x100, 0x100, 0x10, [0]).ToList());
        Assert.Throws<ArgumentOutOfRangeException>(() => ChildSearch.StartsWithin(0x100, -1, 0x10, [0]).ToList());
    }
}
