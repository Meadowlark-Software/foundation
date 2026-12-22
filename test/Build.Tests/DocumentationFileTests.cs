using System.Reflection;
using System.Xml.Linq;

namespace Meadowlark.Foundation.Build.Tests;

public sealed class DocumentationFileTests
{
    [Fact]
    public void PropsTurnOnTheDocumentationFile()
    {
        var properties = ReadProperties("Meadowlark.Foundation.Build.props");

        Assert.Contains(properties, p => p.Name.LocalName == "GenerateDocumentationFile" && p.Value == "true");
    }

    [Fact]
    public void TargetsTurnItOffAndClearItsPathOutsidePackagesAndInTests()
    {
        var turnedOff = ReadProperties("Meadowlark.Foundation.Build.targets")
            .Where(p => p.Name.LocalName is "GenerateDocumentationFile" or "DocumentationFile")
            .ToList();

        Assert.Equal(2, turnedOff.Count);
        Assert.Contains(turnedOff, p => p.Name.LocalName == "GenerateDocumentationFile" && p.Value == "false");
        Assert.Contains(turnedOff, p => p.Name.LocalName == "DocumentationFile" && p.Value.Length == 0);
        Assert.All(turnedOff, p => Assert.Equal(
            "'$(IsPackable)' == 'false' or '$(IsTestProject)' == 'true'",
            (string?)p.Parent?.Attribute("Condition")));
    }

    private static List<XElement> ReadProperties(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"There is no embedded package file named '{name}'.");
        return XDocument.Load(stream)
            .Descendants("PropertyGroup")
            .SelectMany(group => group.Elements())
            .ToList();
    }
}
