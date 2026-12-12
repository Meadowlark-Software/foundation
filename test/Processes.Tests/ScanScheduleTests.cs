namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>How a parallel search divides its work and puts its answer back together.</summary>
/// <remarks>
/// Sound only if the division covers every region exactly once and the merged answer is the sequential one.
/// </remarks>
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
        // One enormous region beside five tiny ones is the shape of a real process; dividing by count would leave the search
        // as slow as the worker holding the big one.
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

        // A budget is per worker, so a share may hold three hundred bytes of it, but never more than its regions have.
        Assert.All(shares, share => Assert.True(share.MaximumBytes <= share.RegionCount * 100L));
    }

    [Fact]
    public void SharesNeverGiveAWorkerMoreThanItsOwnBytes()
    {
        // A share is capped by the bytes it holds, so the total read equals the bytes that exist.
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
        // Not zero shares: a caller that asks a search to run and gets no work back cannot tell that from a
        // search that ran and found nothing.
        var shares = ScanSchedule.For([], maximumBytes: 100, workers: 4);

        Assert.Single(shares);
        Assert.True(shares[0].IsEmpty);
    }

    [Fact]
    public void SharesWithNoBudgetLeftAreEmpty()
    {
        // Zero-length regions are the other way to have nothing in scope, and must not produce a share claiming
        // to cover regions no search will read.
        var shares = ScanSchedule.For([0, 0, 0], maximumBytes: 100, workers: 4);

        Assert.Single(shares);
        Assert.True(shares[0].IsEmpty);
    }

    [Fact]
    public void SharesWithOneWorkerAreTheInScopePrefixOfTheRegionList()
    {
        // The budget is spent in address order, which makes the parallel answer the sequential one; a region past it is
        // not in scope.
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
        // Walking the shares in order reproduces the sequential prefix: nothing past the budget is included and
        // nothing inside it is skipped.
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
        // The boundary may not move backwards: a region larger than every target would otherwise leave the
        // shares after it empty and drop the regions behind them.
        long[] lengths = [1_000, 1, 1, 1];

        var shares = ScanSchedule.For(lengths, maximumBytes: 2_000, workers: 4);

        Assert.Equal(4, shares.SelectMany(share => Enumerable.Range(share.FirstRegion, share.RegionCount)).Distinct().Count());
        Assert.Equal(4, shares.Sum(share => share.RegionCount));
    }

    /// <summary>A worker that has collected its hit quota reads nothing more, whatever its byte budget allows.</summary>
    /// <remarks>
    /// A past bug: worker loops checked only the byte budget, so a worker past its quota handed <c>ChunkedScan</c> a
    /// remaining quota of zero, which it refuses, and the throw surfaced as an <c>AggregateException</c>.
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
        // Shares are contiguous runs, so a reach measured from the wrong index would read another worker's
        // regions.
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
