namespace Meadowlark.Foundation.Build.Analyzers.Tests;

/// <summary>The build properties that mark a project as test code, for theories over the rules that skip it.</summary>
public static class TestCodeTheories
{
    public static TheoryData<string> MarkingProperties => ["IsTestProject", "IsTestSupportProject"];

    internal static BuildProperties Marking(string property) => new(new Dictionary<string, string> { [property] = "true" });
}
