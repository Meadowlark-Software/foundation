namespace Meadowlark.Foundation.Build.Tests;

public sealed class AnalyzerSeverityTests
{
    private const string GlobalConfig = "Meadowlark.Foundation.Build.globalconfig";

    [Theory]
    [InlineData("CA1707")]
    [InlineData("MF0001")]
    [InlineData("MF0002")]
    [InlineData("MF0003")]
    [InlineData("MF0005")]
    [InlineData("MF0006")]
    [InlineData("MF0007")]
    [InlineData("MF0008")]
    [InlineData("MF0009")]
    [InlineData("MF0010")]
    [InlineData("MF0011")]
    [InlineData("MF0015")]
    [InlineData("MF0012")]
    [InlineData("MF0013")]
    [InlineData("MF0014")]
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
    public void EachAnalyzerTheRulesNameIsAWarningTheBuildFailsOn(string diagnosticId)
    {
        var lines = PackageFile.ReadLines(GlobalConfig);

        Assert.Contains($"dotnet_diagnostic.{diagnosticId}.severity = warning", lines);
    }

    [Theory]
    [InlineData("CA1062", "none")]
    [InlineData("CA1000", "suggestion")]
    [InlineData("CA1716", "none")]
    [InlineData("CA1848", "suggestion")]
    [InlineData("CA1873", "suggestion")]
    public void EachAnalyzerTheRulesContradictIsLowered(string diagnosticId, string severity)
    {
        var lines = PackageFile.ReadLines(GlobalConfig);

        Assert.Contains($"dotnet_diagnostic.{diagnosticId}.severity = {severity}", lines);
    }

    [Fact]
    public void NoRuleIsAnErrorThatCountingWouldLeaveFailingTheBuild()
    {
        var settings = PackageFile.ReadLines(GlobalConfig).Where(line => !line.StartsWith('#', StringComparison.Ordinal)).ToList();

        Assert.Contains(settings, line => line.EndsWith("= warning", StringComparison.Ordinal));
        Assert.DoesNotContain(settings, line => line.Contains("error", StringComparison.Ordinal));
    }
}
