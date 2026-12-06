namespace Meadowlark.Foundation.Build.Analyzers.Tests;

public sealed class NullGuardAnalyzerTests
{
    private const string ThrowIfNull = """
        using System;

        public sealed class Guarded
        {
            public Guarded(object value)
            {
                ArgumentNullException.ThrowIfNull(value);
            }
        }
        """;

    private const string CoalesceThrow = """
        using System;

        public sealed class Guarded
        {
            private readonly object _value;

            public Guarded(object? value)
            {
                _value = value ?? throw new ArgumentNullException(nameof(value));
            }
        }
        """;

    private const string BareSuppression = """
        public sealed class Forgiving
        {
            public int Length(string? text) => text!.Length;
        }
        """;

    private const string ExplainedSuppressions = """
        public sealed class Forgiving
        {
            public int Length(string? text) => text!.Length; // Callers check for null first.

            public int Other(string? text)
            {
                // Callers check for null first.
                return text!.Length;
            }
        }
        """;

    private const string ExplainedSuppressionAtTheEndOfAChain = """
        public sealed class Forgiving
        {
            public int Length() => this
                .Find()!.Length; // Find never answers null here.

            private string? Find() => string.Empty;
        }
        """;

    private const string OtherGuards = """
        using System;

        public sealed class Guarded
        {
            private readonly string _name;

            public Guarded(string? name, int count)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(count);
                _name = name ?? throw new InvalidOperationException("A name is needed.");
            }

            public bool IsNamed => _name != null;
        }
        """;

    private static readonly NullGuardAnalyzer Analyzer = new();

    [Theory]
    [InlineData(ThrowIfNull, "ArgumentNullException.ThrowIfNull(value)")]
    [InlineData(CoalesceThrow, "value ?? throw new ArgumentNullException(nameof(value))")]
    [InlineData(BareSuppression, "text!")]
    public async Task EachKindOfNullGuardIsReported(string source, string reported) =>
        Assert.Equal([reported], await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [InlineData(ExplainedSuppressions)]
    [InlineData(ExplainedSuppressionAtTheEndOfAChain)]
    [InlineData(OtherGuards)]
    public async Task ASuppressionWithACommentAndOtherGuardsAreNotReported(string source) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [MemberData(nameof(TestCodeTheories.MarkingProperties), MemberType = typeof(TestCodeTheories))]
    public async Task TestCodeNeedsNoCommentOnASuppression(string property) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, BareSuppression, TestCodeTheories.Marking(property)));

    [Theory]
    [MemberData(nameof(TestCodeTheories.MarkingProperties), MemberType = typeof(TestCodeTheories))]
    public async Task TestCodeStillDropsNullGuards(string property) =>
        Assert.Equal(
            ["ArgumentNullException.ThrowIfNull(value)"],
            await Snippet.ReportedTextAsync(Analyzer, ThrowIfNull, TestCodeTheories.Marking(property)));
}
