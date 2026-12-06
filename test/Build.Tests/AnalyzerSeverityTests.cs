namespace Meadowlark.Foundation.Build.Tests;

public sealed class AnalyzerSeverityTests
{
    private const string GlobalConfig = "Meadowlark.Foundation.Build.globalconfig";

    [Theory]
    [InlineData("CA1707")]
    [InlineData("MF0001")]
    [InlineData("MF0002")]
    [InlineData("MF0003")]
    [InlineData("MF0004")]
    [InlineData("MF0005")]
    [InlineData("MF0006")]
    [InlineData("MF0007")]
    [InlineData("MF0008")]
    [InlineData("MF0009")]
    [InlineData("MF0010")]
    [InlineData("CA1852")]
    [InlineData("CA2016")]
    [InlineData("CA2254")]
    [InlineData("CA1304")]
    [InlineData("CA1305")]
    [InlineData("CA1307")]
    [InlineData("CA1309")]
    [InlineData("CA1310")]
    [InlineData("CA1311")]
    [InlineData("RS0030")]
    public void EachAnalyzerTheRulesNameIsAnError(string diagnosticId)
    {
        var lines = PackageFile.ReadLines(GlobalConfig);

        Assert.Contains($"dotnet_diagnostic.{diagnosticId}.severity = error", lines);
    }

    [Theory]
    [InlineData("CA1062", "none")]
    [InlineData("CA1716", "none")]
    [InlineData("CA1848", "suggestion")]
    [InlineData("CA1873", "suggestion")]
    public void EachAnalyzerTheRulesContradictIsLowered(string diagnosticId, string severity)
    {
        var lines = PackageFile.ReadLines(GlobalConfig);

        Assert.Contains($"dotnet_diagnostic.{diagnosticId}.severity = {severity}", lines);
    }

    // MeadowlarkCountOnly rewrites "= error" and ":error" to warnings; an error written any other way would stay one.
    [Fact]
    public void EveryErrorIsWrittenInAFormTheCountRewrites()
    {
        var settings = PackageFile.ReadLines(GlobalConfig).Where(line => !line.StartsWith('#', StringComparison.Ordinal)).ToList();
        var errors = settings.Where(line => line.Contains("error", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(errors);
        Assert.All(errors, line => Assert.True(
            line.EndsWith("= error", StringComparison.Ordinal) || line.EndsWith(":error", StringComparison.Ordinal),
            $"'{line}' sets an error the count would not rewrite."));
    }
}
