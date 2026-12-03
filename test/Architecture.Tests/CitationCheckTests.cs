using System.Text.RegularExpressions;

namespace Meadowlark.Foundation.Architecture.Tests;

public sealed class CitationCheckTests
{
    private const string CitingComment = """
        // Sealed because of csharp 7.
        public sealed class Cited
        {
        }
        """;

    private const string CitingMessage = """
        public sealed class Cited
        {
            public string Why() => "See AGENTS 3 for why.";
        }
        """;

    private const string CitingDocs = """
        /// <summary>Follows writing-rules 14a.</summary>
        public sealed class Cited
        {
        }
        """;

    private const string CitingTicket = """
        // Works around FND-42.
        public sealed class Cited
        {
        }
        """;

    private const string PlainComment = """
        // Sealed: nothing derives from it, and an unsealed class invites inheritance that breaks its invariants.
        public sealed class Plain
        {
        }
        """;

    private static readonly Regex Ticket = new(@"\b[A-Z]{2,}-\d+\b", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(CitingComment, "csharp 7")]
    [InlineData(CitingMessage, "AGENTS 3")]
    [InlineData(CitingDocs, "writing-rules 14a")]
    public async Task ARuleIdInACommentStringOrDocIsAViolation(string source, string citation)
    {
        var result = await RunAsync(source, [CitationCheck.RuleId]);

        Assert.Contains($"'{citation}'", Assert.Single(result.Violations).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnExtraPatternCatchesATicket()
    {
        var result = await RunAsync(CitingTicket, [CitationCheck.RuleId, Ticket]);

        Assert.Contains("'FND-42'", Assert.Single(result.Violations).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACommentThatExplainsWithoutCitingPasses()
    {
        var result = await RunAsync(PlainComment, [CitationCheck.RuleId]);

        Assert.True(result.Passed);
    }

    private static async Task<CheckResult> RunAsync(string source, IReadOnlyList<Regex> patterns)
    {
        var repository = await new InMemoryRepository().WithFileAsync("src/Code.cs", source);
        return await new CitationCheck(repository.Sources("src"), patterns, []).RunAsync(Token);
    }
}
