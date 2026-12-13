using Meadowlark.Foundation.Platform.Configuration;

namespace Meadowlark.Foundation.Platform.Tests.Configuration;

public sealed class FormatPolicyTests
{
    private static readonly FormatPolicy Policy = FormatPolicy.For("price list", "2.1");

    [Theory]
    [InlineData("2.0")]
    [InlineData("2.1")]
    [InlineData("2.99")]
    public void AVersionWithTheCurrentMajorIsSupported(string version)
    {
        Assert.True(Policy.IsSupported(version));
    }

    [Theory]
    [InlineData("1.0")]
    [InlineData("3.0")]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void AVersionThisBuildDoesNotWriteIsNotSupported(string? version)
    {
        // A blank version answers false, so the caller can name the file.
        Assert.False(Policy.IsSupported(version));
    }

    [Fact]
    public void AListedMajorIsStillReadWhichIsHowARetiredLayoutStaysReadable()
    {
        var policy = FormatPolicy.For("price list", "2.1", "1");

        Assert.True(policy.IsSupported("1.4"));
        Assert.True(policy.IsSupported("2.1"));
        Assert.False(policy.IsSupported("3.0"));
    }

    [Fact]
    public void AnUnsupportedVersionIsRefusedNamingTheActualAndTheCurrentOne()
    {
        var refused = Assert.Throws<InvalidDataException>(() => Policy.EnsureSupported("prices.json", "9.0"));

        Assert.Contains("prices.json", refused.Message, StringComparison.Ordinal);
        Assert.Contains("'9.0'", refused.Message, StringComparison.Ordinal);
        Assert.Contains("'2.1'", refused.Message, StringComparison.Ordinal);
        Assert.Contains("'2.x'", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASupportedVersionIsNotRefused()
    {
        Policy.EnsureSupported("prices.json", "2.7");
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("\t")]
    public void ABlankVersionIsARefusalWithASource(string blank)
    {
        // A blank version is refused naming the file.
        Assert.Throws<ArgumentException>(() => Policy.EnsureSupported("prices.json", blank));
    }

    [Fact]
    public void TheNameAndCurrentVersionArePartOfThePolicy()
    {
        Assert.Equal("price list", Policy.Name);
        Assert.Equal("2.1", Policy.CurrentVersion);
        Assert.Equal("2", Assert.Single(Policy.ReadableMajors));
    }

    [Theory]
    [InlineData("1.4", "1")]
    [InlineData("12", "12")]
    public void TheMajorIsWhatComesBeforeTheFirstPoint(string version, string major) => Assert.Equal(major, FormatPolicy.MajorOf(version));
}
