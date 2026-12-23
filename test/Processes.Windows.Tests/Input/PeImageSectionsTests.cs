using Meadowlark.Foundation.Processes.Windows.Input.Patch;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Tests the check that an RVA is in an executable section.</summary>
/// <remarks>
/// A miscalculated RVA can still be in the image, so a patch relies on this check to refuse one that is not code.
/// </remarks>
public sealed class PeImageSectionsTests
{
    private static readonly PeImageSections Sections = new(new PeImageReader());

    [Fact]
    public void AnRvaInTheCodeSectionIsExecutable()
    {
        var image = PeImageFixture.Build();

        Assert.True(Sections.ContainsExecutableCode(image, PeImageFixture.FunctionRva));
        Assert.True(Sections.ContainsExecutableCode(image, PeImageFixture.CodeRva));
    }

    [Fact]
    public void AnRvaInTheDataSectionIsNotExecutable()
    {
        var image = PeImageFixture.Build();

        Assert.False(Sections.ContainsExecutableCode(image, PeImageFixture.AddressInData));

        // The description names the section.
        Assert.Contains(".data", Sections.Describe(image, PeImageFixture.AddressInData), StringComparison.Ordinal);
    }

    /// <remarks>A wrong <c>e_lfanew</c> or module base produces such an RVA.</remarks>
    [Fact]
    public void AnRvaPastEverySectionIsNotExecutable()
    {
        var image = PeImageFixture.Build();

        Assert.False(Sections.ContainsExecutableCode(image, PeImageFixture.ImageSize - 0x10));
        Assert.Contains("no section", Sections.Describe(image, PeImageFixture.ImageSize - 0x10), StringComparison.Ordinal);
    }

    [Fact]
    public void TheCodeSectionIsNamedInTheDescription()
    {
        var image = PeImageFixture.Build();

        Assert.Contains(".text", Sections.Describe(image, PeImageFixture.FunctionRva), StringComparison.Ordinal);
    }

    /// <remarks>A section count of zero is valid, so it is not a parse failure.</remarks>
    [Fact]
    public void AnImageWithNoSectionsHasNoExecutableCode()
    {
        var image = PeImageFixture.Build();

        // The file header's section count.
        image[0x80 + 4 + 2] = 0;
        image[0x80 + 4 + 3] = 0;

        Assert.False(Sections.ContainsExecutableCode(image, PeImageFixture.FunctionRva));
    }
}
