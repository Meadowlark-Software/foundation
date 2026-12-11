using System.Globalization;

namespace Meadowlark.Foundation.Build.Analyzers.Tests;

public sealed class TypeShapeAnalyzerTests
{
    private static readonly TypeShapeAnalyzer Analyzer = new();

    [Fact]
    public async Task ATypeWithMoreMethodsThanTheLimitIsReportedAndOneAtTheLimitIsNot()
    {
        var diagnostic = Assert.Single(await Snippet.DiagnosticsAsync(Analyzer, WithMethods("Busy", TypeShapeAnalyzer.MaxMethods + 1)));

        Assert.Equal(TypeShapeAnalyzer.MethodsId, diagnostic.Id);
        Assert.Equal("'Busy' has 21 methods; the limit is 20; split it by responsibility", MessageOf(diagnostic));
        Assert.Empty(await Snippet.DiagnosticsAsync(Analyzer, WithMethods("Busy", TypeShapeAnalyzer.MaxMethods)));
    }

    [Fact]
    public async Task TestsDoNotCountTowardTheMethodLimitButTheirHelpersDo()
    {
        var tests = string.Concat(Enumerable.Range(1, TypeShapeAnalyzer.MaxMethods)
            .Select(i => $"[Xunit.Fact] public void F{i}() {{ }} [Xunit.Theory] public void T{i}() {{ }} "));
        var helpers = string.Concat(Enumerable.Range(1, TypeShapeAnalyzer.MaxMethods + 1).Select(i => $"private void H{i}() {{ }} "));
        var source = $$"""
            namespace Xunit { public class FactAttribute : System.Attribute { } public sealed class TheoryAttribute : FactAttribute { } }
            public sealed class ManyTests { {{tests}} }
            public sealed class ManyHelpers { {{tests}}{{helpers}} }
            """;

        Assert.Equal(["ManyHelpers"], await Snippet.ReportedTextAsync(Analyzer, source));
    }

    [Fact]
    public async Task AnAttributeNamedFactOutsideXunitDoesNotMakeATest()
    {
        var methods = string.Concat(Enumerable.Range(1, TypeShapeAnalyzer.MaxMethods + 1).Select(i => $"[Fact] public void M{i}() {{ }} "));
        var source = $$"""
            public sealed class FactAttribute : System.Attribute { }
            public sealed class Busy { {{methods}} }
            """;

        Assert.Equal(["Busy"], await Snippet.ReportedTextAsync(Analyzer, source));
    }

    [Fact]
    public async Task AClassWithTooManyConstructorParametersIsReportedButARecordIsNot()
    {
        var parameters = string.Join(", ", Enumerable.Range(1, TypeShapeAnalyzer.MaxConstructorParameters + 1).Select(i => $"int p{i}"));
        var source = $$"""
            public sealed class Needy { public Needy({{parameters}}) { } }
            public sealed class Primary({{parameters}});
            public sealed record Data({{parameters}});
            """;

        Assert.Equal(["Needy", "Primary"], await Snippet.ReportedTextAsync(Analyzer, source));
    }

    [Fact]
    public async Task ATypeOrMethodLongerThanItsLimitIsReported()
    {
        var methodBody = string.Concat(Enumerable.Repeat("        total++;\n", TypeShapeAnalyzer.MaxMethodLines));
        var longMethod = $"public sealed class Long\n{{\n    public int Run()\n    {{\n        var total = 0;\n{methodBody}        return total;\n    }}\n}}\n";
        var longType = $"public sealed class Tall\n{{\n{string.Concat(Enumerable.Repeat("\n", TypeShapeAnalyzer.MaxTypeLines))}}}\n";

        Assert.Equal([TypeShapeAnalyzer.MethodLinesId], (await Snippet.DiagnosticsAsync(Analyzer, longMethod)).Select(diagnostic => diagnostic.Id));
        Assert.Equal([TypeShapeAnalyzer.TypeLinesId], (await Snippet.DiagnosticsAsync(Analyzer, longType)).Select(diagnostic => diagnostic.Id));
    }

    [Fact]
    public async Task AConstructorPastTheLimitIsItsOwnRule()
    {
        var parameters = string.Join(", ", Enumerable.Range(1, TypeShapeAnalyzer.MaxConstructorParameters + 1).Select(i => $"int p{i}"));

        var diagnostic = Assert.Single(await Snippet.DiagnosticsAsync(Analyzer, $"public sealed class Needy({parameters});"));

        Assert.Equal(TypeShapeAnalyzer.ConstructorParametersId, diagnostic.Id);
    }

    [Fact]
    public async Task AnEditorConfigRaisesOrLowersALimitForItsFiles()
    {
        var source = WithMethods("Busy", TypeShapeAnalyzer.MaxMethods + 1);

        Assert.Empty(await Snippet.DiagnosticsAsync(Analyzer, source, Limit(TypeShapeAnalyzer.MaxMethodsKey, "30")));
        var lowered = Assert.Single(await Snippet.DiagnosticsAsync(Analyzer, WithMethods("Few", 3), Limit(TypeShapeAnalyzer.MaxMethodsKey, "2")));
        Assert.Equal("'Few' has 3 methods; the limit is 2; split it by responsibility", MessageOf(lowered));
        Assert.Single(await Snippet.DiagnosticsAsync(Analyzer, source, Limit(TypeShapeAnalyzer.MaxTypeLinesKey, "30")));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("many")]
    [InlineData("")]
    public async Task ALimitThatIsNotAPositiveWholeNumberIsIgnored(string value)
    {
        var diagnostics = await Snippet.DiagnosticsAsync(
            Analyzer, WithMethods("Busy", TypeShapeAnalyzer.MaxMethods + 1), Limit(TypeShapeAnalyzer.MaxMethodsKey, value));

        Assert.Equal("'Busy' has 21 methods; the limit is 20; split it by responsibility", MessageOf(Assert.Single(diagnostics)));
    }

    private static BuildProperties Limit(string key, string value) => BuildProperties.EditorConfig(new Dictionary<string, string> { [key] = value });

    private static string WithMethods(string name, int count) =>
        $"public sealed class {name} {{ {string.Concat(Enumerable.Range(1, count).Select(i => $"public void M{i}() {{ }} "))}}}";

    private static string MessageOf(Microsoft.CodeAnalysis.Diagnostic diagnostic) => diagnostic.GetMessage(CultureInfo.InvariantCulture);
}
