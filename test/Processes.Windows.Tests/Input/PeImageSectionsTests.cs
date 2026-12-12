using Meadowlark.Foundation.Processes.Windows.Input.Patch;

namespace Meadowlark.Foundation.Processes.Windows.Tests.Input;

/// <summary>Pins the executable-address check, which turns a wrong RVA into a refusal.</summary>
/// <remarks>
/// A mistake in the module-base-plus-RVA chain yields a number in range and somewhere it should not be; the check
/// asks the image itself whether the RVA is code.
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

        // The refusal names where it landed rather than only that it was wrong.
        Assert.Contains(".data", Sections.Describe(image, PeImageFixture.AddressInData), StringComparison.Ordinal);
    }

    /// <summary>An RVA past every section is not code, and is described as belonging to no section.</summary>
    /// <remarks>The shape a wrong <c>e_lfanew</c> or a mis-added module base produces.</remarks>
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

    /// <summary>An image with no section table has no executable code, rather than an exception.</summary>
    /// <remarks>
    /// The section count may legally be zero, and "not code" lets the caller refuse with a description rather than a
    /// parse failure naming the wrong problem.
    /// </remarks>
    [Fact]
    public void AnImageWithNoSectionsHasNoExecutableCode()
    {
        var image = PeImageFixture.Build();

        // Zero the section count in the file header, which is where PeImage reads it from.
        image[0x80 + 4 + 2] = 0;
        image[0x80 + 4 + 3] = 0;

        Assert.False(Sections.ContainsExecutableCode(image, PeImageFixture.FunctionRva));
    }
}
