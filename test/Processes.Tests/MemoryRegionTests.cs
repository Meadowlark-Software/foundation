namespace Meadowlark.Foundation.Processes.Tests;

/// <summary>The region vocabulary: what a region <i>is</i>, and which regions a search <i>wants</i>.</summary>
/// <remarks>
/// A wrong answer here is a search that silently walks the wrong half of the address space. The <c>MEM_*</c> decode
/// is Windows-only and is not tested here.
/// </remarks>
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
        // Tested one pair at a time rather than through the aggregate flags: a `Matches` that answered `true`
        // for everything would pass a test that only asked about `All`, the scope nobody searches with.
        var region = new MemoryRegion(BaseAddress: 0x1000, Size: 0x1000, IsReadable: true, Origin: origin);

        Assert.Equal(expected, region.Matches(scope));
    }

    [Fact]
    public void AnUnknownOriginMatchesNoScopeAtAll()
    {
        // A free or reserved page the platform did not describe is never walked, even under `All`: reading it as a heap
        // would report unreadable chunks as evidence of having looked.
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
        // The distinction the origin vocabulary exists for: runtime state is private, a module's pages hold
        // what the compiler put there, and a target may map its own data.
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
        // `Kind` is what a diagnostic prints when it says where a hit is, so two origins reading the same is a
        // diagnostic that cannot tell "a static the compiler emitted" from "runtime state".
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
        // Readability is the platform's verdict and the record carries it rather than deriving it,
        // which is what lets `IsMapped` tell "not readable" from "no such region".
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
        // One line for a dump: where, how big, whether readable, and what it is part of, with hexadecimal addresses.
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
