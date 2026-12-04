using System.Globalization;

namespace Meadowlark.Foundation.Build.Analyzers.Tests;

public sealed class TypeShapeAnalyzerTests
{
    private static readonly TypeShapeAnalyzer Analyzer = new();

    [Fact]
    public async Task ATypeWithMoreMethodsThanTheLimitIsReportedAndOneAtTheLimitIsNot()
    {
        var diagnostic = Assert.Single(await Snippet.DiagnosticsAsync(Analyzer, WithMethods("Busy", TypeShapeAnalyzer.MaxMethods + 1)));

        Assert.Equal("'Busy' has 21 methods; the limit is 20; split it by responsibility", MessageOf(diagnostic));
        Assert.Empty(await Snippet.DiagnosticsAsync(Analyzer, WithMethods("Busy", TypeShapeAnalyzer.MaxMethods)));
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

        Assert.Equal(["Run"], await Snippet.ReportedTextAsync(Analyzer, longMethod));
        Assert.Equal(["Tall"], await Snippet.ReportedTextAsync(Analyzer, longType));
    }

    private static string WithMethods(string name, int count) =>
        $"public sealed class {name} {{ {string.Concat(Enumerable.Range(1, count).Select(i => $"public void M{i}() {{ }} "))}}}";

    private static string MessageOf(Microsoft.CodeAnalysis.Diagnostic diagnostic) => diagnostic.GetMessage(CultureInfo.InvariantCulture);
}
