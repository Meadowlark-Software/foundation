namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>Tests how a parallel search divides its regions and byte budget between workers.</summary>
/// <remarks>The shares must cover the same bytes, each once, that a sequential search would read.</remarks>
public sealed class ScanScheduleTests
{
    [Fact]
    public void SharesCoverEveryRegionExactlyOnce()
    {
        long[] lengths = [16, 16, 16, 16, 16, 16, 16];

        var shares = ScanSchedule.For(lengths, maximumBytes: 1_000, workers: 3);

        var covered = shares.SelectMany(share => Enumerable.Range(share.FirstRegion, share.RegionCount)).ToList();

        Assert.Equal(Enumerable.Range(0, lengths.Length), covered);
    }

    [Fact]
    public void SharesAreDividedByBytesRatherThanByRegionCount()
    {
        // A real process has a few very large regions and many small ones, so dividing by count would leave most of the
        // bytes to one worker.
        long[] lengths = [1_000_000, 1, 1, 1, 1, 1];

        var shares = ScanSchedule.For(lengths, maximumBytes: 2_000_000, workers: 2);

        Assert.Equal(0, shares[0].FirstRegion);
        Assert.Equal(1, shares[0].RegionCount);
        Assert.Equal(1, shares[1].FirstRegion);
        Assert.Equal(5, shares[1].RegionCount);
    }

    [Fact]
    public void SharesHandTheBudgetOutWithoutSpendingItTwiceOrLeavingItUnspent()
    {
        long[] lengths = [100, 100, 100, 100, 100, 100, 100];
        const long Budget = 301;

        var shares = ScanSchedule.For(lengths, Budget, workers: 3);

        Assert.Equal(Budget, shares.Sum(share => share.MaximumBytes));

        Assert.All(shares, share => Assert.True(share.MaximumBytes <= share.RegionCount * 100L));
    }

    [Fact]
    public void SharesNeverGiveAWorkerMoreThanItsOwnBytes()
    {
        long[] lengths = [10, 10, 10];

        var shares = ScanSchedule.For(lengths, maximumBytes: 1_000_000, workers: 3);

        Assert.Equal(30, shares.Sum(share => share.MaximumBytes));
    }

    [Fact]
    public void SharesAskForNoMoreWorkersThanThereAreRegions()
    {
        long[] lengths = [10, 10];

        var shares = ScanSchedule.For(lengths, maximumBytes: 100, workers: 8);

        Assert.Equal(2, shares.Length);
        Assert.All(shares, share => Assert.Equal(1, share.RegionCount));
    }

    [Fact]
    public void SharesWithAnEmptyRegionListAreOneEmptyShare()
    {
        var shares = ScanSchedule.For([], maximumBytes: 100, workers: 4);

        Assert.Single(shares);
        Assert.True(shares[0].IsEmpty);
    }

    [Fact]
    public void SharesWithNoBudgetLeftAreEmpty()
    {
        // Regions with no bytes are the same as no regions.
        var shares = ScanSchedule.For([0, 0, 0], maximumBytes: 100, workers: 4);

        Assert.Single(shares);
        Assert.True(shares[0].IsEmpty);
    }

    [Fact]
    public void SharesWithOneWorkerAreTheInScopePrefixOfTheRegionList()
    {
        // The budget is spent in address order, so it ends inside the second region and never reaches the third.
        long[] lengths = [10, 20, 30];

        var shares = ScanSchedule.For(lengths, maximumBytes: 25, workers: 1);

        Assert.Single(shares);
        Assert.Equal(0, shares[0].FirstRegion);
        Assert.Equal(2, shares[0].RegionCount);
        Assert.Equal(25, shares[0].MaximumBytes);
    }

    [Fact]
    public void SharesCoverTheSameAddressOrderPrefixTheSequentialSearchWouldRead()
    {
        // The shares, read in order, must cover the bytes a sequential search would read before its budget ran out.
        long[] lengths = [5, 0, 40, 7, 900, 12];
        const long Budget = 61;

        var shares = ScanSchedule.For(lengths, Budget, workers: 3);

        var claimed = new long[lengths.Length];

        foreach (var share in shares)
        {
            var left = share.MaximumBytes;

            for (var index = share.FirstRegion; index < share.FirstRegion + share.RegionCount; index++)
            {
                var taken = Math.Min(lengths[index], left);
                claimed[index] += taken;
                left -= taken;
            }
        }

        Assert.Equal(Budget, claimed.Sum());

        var expected = new long[lengths.Length];
        var remaining = Budget;

        for (var index = 0; index < lengths.Length; index++)
        {
            expected[index] = Math.Min(lengths[index], remaining);
            remaining -= expected[index];
        }

        Assert.Equal(expected, claimed);
    }

    [Fact]
    public void SharesRefuseNegativeLengthsAndNonPositiveBudgetsOrWorkers()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ScanSchedule.For([-1], maximumBytes: 10, workers: 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ScanSchedule.For([1], maximumBytes: 0, workers: 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ScanSchedule.For([1], maximumBytes: 10, workers: 0));
    }

    [Fact]
    public void SharesDoNotLoseARegionWhenAnEarlyOneCoversItsTarget()
    {
        // The first region is larger than every share's target, and the regions after it must still be covered.
        long[] lengths = [1_000, 1, 1, 1];

        var shares = ScanSchedule.For(lengths, maximumBytes: 2_000, workers: 4);

        Assert.Equal(4, shares.SelectMany(share => Enumerable.Range(share.FirstRegion, share.RegionCount)).Distinct().Count());
        Assert.Equal(4, shares.Sum(share => share.RegionCount));
    }

    /// <remarks>
    /// A worker that kept reading would pass <c>ChunkedScan</c> a maximum of 0, which throws, and the search would fail with
    /// an <c>AggregateException</c>.
    /// </remarks>
    [Fact]
    public void AWorkerThatHasCollectedItsQuotaReadsNoMoreRegions()
    {
        long[] lengths = [16, 16, 16];
        var share = new ScanShare(FirstRegion: 0, RegionCount: 3, MaximumBytes: 48);

        Assert.Equal(0, share.Reachable(lengths, found: 16, maximum: 16));
        Assert.Equal(0, share.Reachable(lengths, found: 17, maximum: 16));

        Assert.Equal(3, share.Reachable(lengths, found: 15, maximum: 16));
        Assert.Equal(3, share.Reachable(lengths, found: 0, maximum: 16));
    }

    [Fact]
    public void AnExhaustedByteBudgetAlsoReadsNoMoreRegions()
    {
        long[] lengths = [16, 16, 16];
        var share = new ScanShare(FirstRegion: 0, RegionCount: 3, MaximumBytes: 0);

        Assert.Equal(0, share.Reachable(lengths, found: 0, maximum: 16));
    }

    [Fact]
    public void AShareThatStartsLaterMeasuresItsReachFromItsOwnFirstRegion()
    {
        long[] lengths = [16, 16, 16, 16];
        var share = new ScanShare(FirstRegion: 2, RegionCount: 2, MaximumBytes: 24);

        Assert.Equal(2, share.Reachable(lengths, found: 0, maximum: 16));
    }

    [Fact]
    public void ReachableRefusesANegativeHitCount()
    {
        long[] lengths = [16];

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ScanShare(0, 1, 16).Reachable(lengths, found: -1, maximum: 4));
    }
}
