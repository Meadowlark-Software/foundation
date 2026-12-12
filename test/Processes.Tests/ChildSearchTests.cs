namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>The placement rule behind a search for a parent's children.</summary>
/// <remarks>
/// The failures guarded are silent in a live process: a start reported from bytes the read never held, or one
/// structure reported once per chunk boundary it sits near.
/// </remarks>
public sealed class ChildSearchTests
{
    [Fact]
    public void OffsetsSpanTheChildAtEveryAlignedOffsetAndIncludeItsEnd()
    {
        // A back-pointer in the child's last qword is findable, which is why the span's own end is a candidate.
        Assert.Equal([0, 8, 16, 24], ChildSearch.Offsets(24));
    }

    [Fact]
    public void OffsetsOfASpanShorterThanAPointerYieldOnlyTheOffsetZero()
    {
        // Four bytes cannot hold an eight-byte pointer, so the only candidate is the match itself; the end is
        // still included because a span that lands exactly on a pointer is one.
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
        // Only offsets that both fit inside the chunk and leave the whole child in hand are candidates, so the
        // window still contains the documented 0x860 rather than being trimmed to it.
        var starts = ChildSearch.StartsWithin(0x1000, 0x860, 0x880, ChildSearch.Offsets(0x880)).ToList();

        Assert.Equal(241, starts.Count);
        Assert.Equal(0x780, starts[0]);
        Assert.Equal(0, starts[^1]);
    }

    [Fact]
    public void StartsWithinASpanThatRunsPastTheChunkIsNotReported()
    {
        // 0x1000 bytes are in hand and the child is 0x100 long: the match at 0xF00 fits, and 0xF08 would end past the read.
        var insideChunk = ChildSearch.StartsWithin(0x1000, 0xF00, 0x100, [0]).ToList();
        var pastTheEnd = ChildSearch.StartsWithin(0x1000, 0xF08, 0x100, [0]).ToList();

        Assert.Equal([0xF00], insideChunk);
        Assert.Empty(pastTheEnd);
    }

    [Fact]
    public void StartsWithinASpanThatEndsExactlyAtTheChunkIsReported()
    {
        // The boundary is inclusive: a child whose last byte is the chunk's last byte is fully in hand.
        var starts = ChildSearch.StartsWithin(0x100, 0x80, 0x80, [0x80]).ToList();

        Assert.Equal([0], starts);
    }

    [Fact]
    public void StartsWithinABackPointerBeforeItsOwnStructureIsNotReported()
    {
        // A match near the start of a chunk cannot be the field of a structure that would begin before the
        // chunk does.
        var starts = ChildSearch.StartsWithin(0x1000, 0x8, 0x40, ChildSearch.Offsets(0x40)).ToList();

        Assert.Equal([8, 0], starts);
    }

    [Fact]
    public void StartsWithinAStartNearAChunkBoundaryIsClaimedByTheChunkThatHoldsItsBytes()
    {
        // A search reads chunks with a span of overlap, so two reads see the same back-pointer, and only the one with the
        // bytes in front of it can vouch for the structure's start.
        var offsets = ChildSearch.Offsets(0x40);

        var fromFirstChunk = ChildSearch.StartsWithin(0x100, 0xE0, 0x40, offsets).ToList();
        var fromSecondChunk = ChildSearch.StartsWithin(0x100, 0x20, 0x40, offsets).ToList();

        // Containment is the guarantee the reader relies on: the overlapping read has only 0x20 bytes in
        // front of the pointer, so every start it yields is away from the truth.
        Assert.Equal([0xC0, 0xB8, 0xB0, 0xA8, 0xA0], fromFirstChunk);
        Assert.Equal([0x20, 0x18, 0x10, 0x8, 0x0], fromSecondChunk);
        Assert.DoesNotContain(0xC0, fromSecondChunk);
    }

    [Fact]
    public void StartsWithinTheArtifactsOwnOffsetIsTheOnlyOneTried()
    {
        // A hunt that already knows where the back-pointer sits asks a narrower question: the answer must be
        // that one offset rather than a window that contains it.
        var starts = ChildSearch.StartsWithin(0x1000, 0x860, 0x880, [0x860]).ToList();

        Assert.Equal([0], starts);
    }

    [Fact]
    public void StartsWithinANegativeOffsetIsNotTried()
    {
        // A structure's back-pointer cannot sit before the structure; a negative offset would put the start
        // after the match, a candidate that reads as valid and is not.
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
