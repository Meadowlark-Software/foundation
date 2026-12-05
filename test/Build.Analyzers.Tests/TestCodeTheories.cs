namespace Meadowlark.Foundation.Build.Analyzers.Tests;

public static class TestCodeTheories
{
    public static TheoryData<string> MarkingProperties => ["IsTestProject", "IsTestSupportProject"];

    internal static BuildProperties Marking(string property) => new(new Dictionary<string, string> { [property] = "true" });
}
