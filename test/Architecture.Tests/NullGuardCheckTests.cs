namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class NullGuardCheckTests
{
    private const string ThrowIfNull = """
        public sealed class Guarded
        {
            public Guarded(object value)
            {
                ArgumentNullException.ThrowIfNull(value);
            }
        }
        """;

    private const string CoalesceThrow = """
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

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(ThrowIfNull, "ThrowIfNull")]
    [InlineData(CoalesceThrow, "after ??")]
    [InlineData(BareSuppression, "without a comment")]
    public async Task EachKindOfNullGuardIsAViolation(string source, string expected)
    {
        var result = await RunAsync(source);

        Assert.Contains(expected, Assert.Single(result.Violations).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANullForgivingOperatorWithACommentBesideOrAbovePasses()
    {
        var result = await RunAsync(ExplainedSuppressions);

        Assert.True(result.Passed);
    }

    private static async Task<CheckResult> RunAsync(string source)
    {
        var repository = await new InMemoryRepository().WithFileAsync("src/Code.cs", source);
        return await new NullGuardCheck(repository.Sources("src"), []).RunAsync(Token);
    }
}
