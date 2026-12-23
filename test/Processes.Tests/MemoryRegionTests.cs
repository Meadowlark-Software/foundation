namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>Tests which regions each search scope includes, and how a region is described.</summary>
/// <remarks>The conversion from <c>MEM_*</c> values is Windows-only and is not tested here.</remarks>
public sealed class MemoryRegionTests
{
    [Theory]
    [InlineData(MemoryOrigin.Private, MemoryScope.Private, true)]
    [InlineData(MemoryOrigin.Private, MemoryScope.Mapped, false)]
    [InlineData(MemoryOrigin.Private, MemoryScope.Image, false)]
    [InlineData(MemoryOrigin.Mapped, MemoryScope.Private, false)]
    [InlineData(MemoryOrigin.Mapped, MemoryScope.Mapped, true)]
    [InlineData(MemoryOrigin.Mapped, MemoryScope.Image, false)]
    [InlineData(MemoryOrigin.Image, MemoryScope.Private, false)]
    [InlineData(MemoryOrigin.Image, MemoryScope.Mapped, false)]
    [InlineData(MemoryOrigin.Image, MemoryScope.Image, true)]
    public void AnOriginMatchesTheScopeThatNamesItAndNoOther(
        MemoryOrigin origin,
        MemoryScope scope,
        bool expected)
    {
        // Each pair is tested because a `Matches` that always returned `true` would pass a test of only `All`.
        var region = new MemoryRegion(BaseAddress: 0x1000, Size: 0x1000, IsReadable: true, Origin: origin);

        Assert.Equal(expected, region.Matches(scope));
    }

    [Fact]
    public void AnUnknownOriginMatchesNoScopeAtAll()
    {
        // An undescribed page, such as a free or reserved one, is not searched even with `All`.
        var region = new MemoryRegion(
            BaseAddress: 0x1000,
            Size: 0x1000,
            IsReadable: false,
            Origin: MemoryOrigin.Unknown);

        Assert.False(region.Matches(MemoryScope.All));
        Assert.False(region.Matches(MemoryScope.Searchable));
        Assert.False(region.Matches(MemoryScope.Private));
    }

    [Fact]
    public void SearchableIsRuntimeStateAndNotAModulesOwnPages()
    {
        // Runtime state is in private allocations and in data the target maps, not in a module's pages.
        var privateRegion = new MemoryRegion(
            BaseAddress: 0x1000,
            Size: 0x1000,
            IsReadable: true,
            Origin: MemoryOrigin.Private);
        var mappedRegion = new MemoryRegion(
            BaseAddress: 0x2000,
            Size: 0x1000,
            IsReadable: true,
            Origin: MemoryOrigin.Mapped);
        var imageRegion = new MemoryRegion(
            BaseAddress: 0x3000,
            Size: 0x1000,
            IsReadable: true,
            Origin: MemoryOrigin.Image);

        Assert.True(privateRegion.Matches(MemoryScope.Searchable));
        Assert.True(mappedRegion.Matches(MemoryScope.Searchable));
        Assert.False(imageRegion.Matches(MemoryScope.Searchable));

        Assert.True(imageRegion.Matches(MemoryScope.All));
    }

    [Fact]
    public void EveryOriginTheReaderCanReportIsNamedDistinctlyInWords()
    {
        // Diagnostics print `Kind`, so each origin needs its own description.
        var names = new[] { MemoryOrigin.Private, MemoryOrigin.Mapped, MemoryOrigin.Image }
            .Select(origin => new MemoryRegion(
                BaseAddress: 0x1000,
                Size: 0x1000,
                IsReadable: true,
                Origin: origin).Kind)
            .ToList();

        Assert.Equal(3, names.Distinct(StringComparer.Ordinal).Count());
        Assert.All(names, name => Assert.False(string.IsNullOrWhiteSpace(name)));
    }

    [Fact]
    public void AnUnreadableRegionKeepsThatVerdictAndSaysSoInWords()
    {
        // The platform decides whether a region is readable; the record does not derive it.
        var region = new MemoryRegion(
            BaseAddress: 0x1000,
            Size: 0x1000,
            IsReadable: false,
            Origin: MemoryOrigin.Private);

        Assert.False(region.IsReadable);
        Assert.Contains("unreadable", region.ToString(), StringComparison.Ordinal);

        var readable = region with { IsReadable = true };

        Assert.True(readable.IsReadable);
        Assert.Contains("readable", readable.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ToStringNamesTheExtentTheReadabilityAndTheKind()
    {
        var region = new MemoryRegion(
            BaseAddress: unchecked((nint)0x7FF6_0A2B_0000L),
            Size: 0x4000,
            IsReadable: true,
            Origin: MemoryOrigin.Image);

        var text = region.ToString();

        Assert.Contains("0x7FF60A2B0000", text, StringComparison.Ordinal);
        Assert.Contains("size 0x4000", text, StringComparison.Ordinal);
        Assert.Contains("readable", text, StringComparison.Ordinal);
        Assert.Contains(region.Kind, text, StringComparison.Ordinal);
    }
}
