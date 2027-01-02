namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>Tests the text of a search's result, which a person reads to judge a search that found nothing.</summary>
public sealed class SearchResultTests
{
    private const long SixtyFourMebibytes = 64 * 1024 * 1024;

    [Fact]
    public void ACompleteSearchIsDescribedByItsCounts()
    {
        var result = new SearchResult<nint>(Hits: [1, 2], BytesScanned: SixtyFourMebibytes, RegionsScanned: 9, ChunksUnreadable: 0, StoppedAtBudget: false);

        Assert.Equal("2 hit(s) in 64 MiB across 9 region(s)", result.ToString());
    }

    [Fact]
    public void ASearchThatSkippedChunksOrStoppedAtItsBudgetSaysSo()
    {
        var result = new SearchResult<PointerHit>(Hits: [], BytesScanned: SixtyFourMebibytes, RegionsScanned: 9, ChunksUnreadable: 3, StoppedAtBudget: true);

        Assert.Equal("0 hit(s) in 64 MiB across 9 region(s), 3 chunk(s) unreadable, stopped at its byte budget", result.ToString());
    }
}
