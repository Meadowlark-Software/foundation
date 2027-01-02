namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>Tests how the hits of several workers are merged.</summary>
public sealed class ScanMergeTests
{
    [Fact]
    public void OrderedSortsHitsFromWorkersThatFinishedInAnyOrder()
    {
        List<long>[] parts = [[900, 1_100], [50, 300], [700]];

        var merged = ScanMerge.Ordered(parts.Select(part => (IReadOnlyList<long>)part), hit => hit, maximum: 10);

        Assert.Equal([50, 300, 700, 900, 1_100], merged);
    }

    [Fact]
    public void OrderedKeepsTheLowestHitsRatherThanTheFirstOnesToArrive()
    {
        // Taking the first hits to arrive would drop a later worker's lower addresses.
        List<long>[] parts = [[100, 200, 300], [1, 2]];

        var merged = ScanMerge.Ordered(parts.Select(part => (IReadOnlyList<long>)part), hit => hit, maximum: 3);

        Assert.Equal([1, 2, 100], merged);
    }

    [Fact]
    public void OrderedKeepsEverythingWhenTheCapIsNotReached()
    {
        List<long>[] parts = [[3], [1], [2]];

        var merged = ScanMerge.Ordered(parts.Select(part => (IReadOnlyList<long>)part), hit => hit, maximum: 10);

        Assert.Equal([1, 2, 3], merged);
    }

    [Fact]
    public void OrderedWithNoHitsIsEmpty()
    {
        List<long>[] parts = [[], []];

        Assert.Empty(ScanMerge.Ordered(parts.Select(part => (IReadOnlyList<long>)part), hit => hit, maximum: 5));
    }

    [Fact]
    public void OrderedMergesValueAndChildHitsByTheirOwnAddress()
    {
        IReadOnlyList<ValueOffset>[] values = [[new(80, 1), new(20, 2)], [new(50, 3)]];
        IReadOnlyList<ChildOffset>[] children = [[new(80, 0x10)], [new(50, 0x20), new(90, 0x30)]];

        Assert.Equal([20L, 50L, 80L], ScanMerge.Ordered(values, hit => hit.Offset, maximum: 8).Select(hit => hit.Offset));
        Assert.Equal([50L, 80L, 90L], ScanMerge.Ordered(children, hit => hit.Start, maximum: 8).Select(hit => hit.Start));
    }

    [Fact]
    public void OrderedReadsItsPartsOnlyOnce()
    {
        // A sequence can yield its parts only once, so a second read would lose every hit without an error.
        var parts = new Queue<IReadOnlyList<long>>([[900], [50, 300]]);

        Assert.Equal([50, 300, 900], ScanMerge.Ordered(Drain(parts), hit => hit, maximum: 10));
    }

    [Fact]
    public void OrderedRefusesANonPositiveCap()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ScanMerge.Ordered<long>([], hit => hit, maximum: 0));
    }

    private static IEnumerable<IReadOnlyList<long>> Drain(Queue<IReadOnlyList<long>> parts)
    {
        while (parts.TryDequeue(out var part))
        {
            yield return part;
        }
    }
}
