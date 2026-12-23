namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>Tests the set of readable ranges a reader keeps within one pass.</summary>
public sealed class ReadableRangesTests
{
    [Fact]
    public void NoRangeCoversNothing() =>
        Assert.False(ReadableRanges.None.Covers(0x1000, 0x1008));

    [Theory]
    [InlineData(0x1000UL, 0x1008UL, true)]
    [InlineData(0x1FF8UL, 0x2000UL, true)]
    [InlineData(0x0FF8UL, 0x1008UL, false)]
    [InlineData(0x1FF8UL, 0x2008UL, false)]
    [InlineData(0x3000UL, 0x3008UL, false)]
    public void ARangeCoversOnlyWhatLiesWhollyInsideIt(ulong start, ulong end, bool covered) =>
        Assert.Equal(covered, ReadableRanges.None.With(0x1000, 0x2000).Covers(start, end));

    [Fact]
    public void TouchingAndOverlappingRangesMergeIntoOne()
    {
        var ranges = ReadableRanges.None
            .With(0x5000, 0x6000)
            .With(0x1000, 0x2000)
            .With(0x2000, 0x3000)
            .With(0x2800, 0x5800);

        Assert.Equal(1, ranges.Count);
        Assert.True(ranges.Covers(0x1000, 0x6000));
    }

    [Fact]
    public void ApartRangesStaySeparateAndAGapIsNotCovered()
    {
        var ranges = ReadableRanges.None.With(0x3000, 0x4000).With(0x1000, 0x2000);

        Assert.Equal(2, ranges.Count);
        Assert.True(ranges.Covers(0x3000, 0x3010));
        Assert.False(ranges.Covers(0x1FF0, 0x3010));
    }

    [Fact]
    public void AnEmptyRangeIsRefused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadableRanges.None.With(0x1000, 0x1000));
}
