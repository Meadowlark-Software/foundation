namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>The read counts a counting reader reports between two points.</summary>
public sealed class MemoryReadCountsTests
{
    [Fact]
    public void SinceAnEarlierCountIsTheDifferenceOfEachTotal()
    {
        var earlier = new MemoryReadCounts(Reads: 10, Queries: 12, Bytes: 400);
        var later = new MemoryReadCounts(Reads: 25, Queries: 31, Bytes: 1_000);

        Assert.Equal(new MemoryReadCounts(15, 19, 600), later.Since(earlier));
    }
}
