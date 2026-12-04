namespace Meadowlark.Foundation.Build.Analyzers.Tests;

public sealed class PrimaryConstructorAnalyzerTests
{
    private const string Stateful = """
        public sealed class Counter(int start)
        {
            public int Next() => start + 1;
        }
        """;

    private const string PassedToBase = """
        public abstract class Named
        {
            protected Named(string name)
            {
                Name = name;
            }

            public string Name { get; }
        }

        public sealed class Widget(string name) : Named(name);
        """;

    private const string Unused = "public sealed class Marker(int unused);";

    private const string Record = """
        public sealed record Point(int X)
        {
            public int Twice => X * 2;
        }
        """;

    private static readonly PrimaryConstructorAnalyzer Analyzer = new();

    [Fact]
    public async Task AParameterUsedAsStateIsReportedOnTheClass()
    {
        var diagnostic = Assert.Single(await Snippet.DiagnosticsAsync(Analyzer, Stateful));

        Assert.Contains("'Counter' uses its primary constructor parameter 'start'", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(PassedToBase)]
    [InlineData(Unused)]
    [InlineData(Record)]
    public async Task ParametersOnlyPassedToTheBaseUnusedOrOfARecordAreNotReported(string source) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [MemberData(nameof(TestCodeTheories.MarkingProperties), MemberType = typeof(TestCodeTheories))]
    public async Task TestCodeIsSkipped(string property) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, Stateful, TestCodeTheories.Marking(property)));
}
