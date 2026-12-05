namespace Meadowlark.Foundation.Build.Analyzers.Tests;

public sealed class ImplementationNameAnalyzerTests
{
    private static readonly ImplementationNameAnalyzer Analyzer = new();

    [Theory]
    [InlineData("public sealed class PriceSourceImpl { }", "PriceSourceImpl")]
    [InlineData("public sealed class PriceSourceImplementation { }", "PriceSourceImplementation")]
    [InlineData("public interface IPriceSource { }\npublic sealed class DefaultPriceSource : IPriceSource { }", "DefaultPriceSource")]
    [InlineData("public interface IPriceSource { }\npublic interface ICachedPriceSource : IPriceSource { }\npublic sealed class DefaultPriceSource : ICachedPriceSource { }", "DefaultPriceSource")]
    public async Task AClassNamedForBeingAnImplementationIsReported(string source, string reported) =>
        Assert.Equal([reported], await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [InlineData("public sealed class HttpPriceSource { }")]
    [InlineData("public sealed class Defaults { }")]
    [InlineData("public sealed class Defaulted { }")]
    [InlineData("public sealed class Impl { }")]
    [InlineData("public interface IDefaultSettings { }")]
    [InlineData("public sealed class DefaultBuilderBody { }")]
    [InlineData("public interface IBuilder { }\npublic sealed class DefaultBuilderBody : IBuilder { }")]
    [InlineData("public interface IPriceSource { }\npublic sealed record DefaultPriceSource : IPriceSource;")]
    [InlineData("public sealed record PriceSourceImpl;")]
    public async Task OtherNamesAreNotReported(string source) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [MemberData(nameof(TestCodeTheories.MarkingProperties), MemberType = typeof(TestCodeTheories))]
    public async Task TestCodeIsSkipped(string property) => Assert.Empty(await Snippet.ReportedTextAsync(
        Analyzer, "public sealed class PriceSourceImpl { }", TestCodeTheories.Marking(property)));
}
