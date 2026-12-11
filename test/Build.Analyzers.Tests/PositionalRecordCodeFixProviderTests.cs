using Meadowlark.Foundation.Build.CodeFixes;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;

namespace Meadowlark.Foundation.Build.Analyzers.Tests;

public sealed class PositionalRecordCodeFixProviderTests
{
    private static readonly PositionalRecordAnalyzer Analyzer = new();
    private static readonly PositionalRecordCodeFixProvider Provider = new();

    private const string Wide = "public sealed record Wide(int A, int B, int C, int D);\n";
    private const string Many = "public sealed record Many(int A, int B, int C, params int[] D);\n";
    private const string Labels = "public sealed record Labels(int A, int B, int C, params object[] D);\n";
    private const string Make = "public static class Make { public static object It() => ";
    private const string End = "; }";

    [Theory]
    [InlineData(Wide, "new Wide(1, 2, 3, 4)", "new Wide(A: 1, B: 2, C: 3, D: 4)")]
    [InlineData(Wide, "new Wide(A: 1, 2, C: 3, 4)", "new Wide(A: 1, B: 2, C: 3, D: 4)")]
    [InlineData(Wide, "new Wide(1, 2, D: 4, C: 3)", "new Wide(A: 1, B: 2, D: 4, C: 3)")]
    [InlineData(Wide, "(Wide)new(1, 2, 3, 4)", "(Wide)new(A: 1, B: 2, C: 3, D: 4)")]
    [InlineData(Wide, "new Wide(1, 2, 3, 4) { A = 5 }", "new Wide(A: 1, B: 2, C: 3, D: 4) { A = 5 }")]
    [InlineData(Wide, "new Wide(1, 2, 3, 4) with { A = 5 }", "new Wide(A: 1, B: 2, C: 3, D: 4) with { A = 5 }")]
    [InlineData(
        "public sealed record Keyed(int @class, int @event, int record, int D);\n",
        "new Keyed(1, 2, 3, 4)",
        "new Keyed(@class: 1, @event: 2, record: 3, D: 4)")]
    public async Task EachArgumentPassedByPositionIsNamedAfterTheParameterAtItsPosition(string record, string call, string named) =>
        Assert.Equal(record + Make + named + End, await CodeFix.FixedAsync(Analyzer, Provider, record + Make + call + End));

    [Theory]
    [InlineData(Many, "new Many(1, 2, 3)", "new Many(A: 1, B: 2, C: 3)")]
    [InlineData(Many, "new Many(1, 2, 3, 4)", "new Many(A: 1, B: 2, C: 3, D: 4)")]
    [InlineData(Many, "new Many(1, 2, 3, 4, 5, 6)", "new Many(A: 1, B: 2, C: 3, D: [4, 5, 6])")]
    [InlineData(Many, "new Many(1, 2, 3, new[] { 4, 5 })", "new Many(A: 1, B: 2, C: 3, D: new[] { 4, 5 })")]
    [InlineData(Labels, "new Labels(1, 2, 3, \"four\")", "new Labels(A: 1, B: 2, C: 3, D: \"four\")")]
    [InlineData(Labels, "new Labels(1, 2, 3, null)", "new Labels(A: 1, B: 2, C: 3, D: null)")]
    [InlineData(Labels, "new Labels(1, 2, 3, \"four\", 5)", "new Labels(A: 1, B: 2, C: 3, D: [\"four\", 5])")]
    [InlineData(
        "public sealed record Pair<T>(T A, T B, T C, params T[] D);\n",
        "new Pair<int>(1, 2, 3, 4, 5)",
        "new Pair<int>(A: 1, B: 2, C: 3, D: [4, 5])")]
    [InlineData(
        "public sealed record Bag(int A, int B, int C, params System.Collections.Generic.List<int> D);\n",
        "new Bag(1, 2, 3, 4, 5)",
        "new Bag(A: 1, B: 2, C: 3, D: [4, 5])")]
    public async Task ParamsArgumentsAreNamedAsOneCollectionOnlyWhenThereAreSeveral(string record, string call, string named) =>
        Assert.Equal(record + Make + named + End, await CodeFix.FixedAsync(Analyzer, Provider, record + Make + call + End));

    [Fact]
    public async Task CommentsLineBreaksAndIndentationAroundTheArgumentsAreKept()
    {
        const string Source = Wide + """
            public static class Make
            {
                public static Wide It() => new Wide(
                    1, // first
                    /* second */ 2,
                    3
                    , 4 /* last */);
            }
            """;
        const string Named = Wide + """
            public static class Make
            {
                public static Wide It() => new Wide(
                    A: 1, // first
                    /* second */ B: 2,
                    C: 3
                    , D: 4 /* last */);
            }
            """;

        Assert.Equal(Named, await CodeFix.FixedAsync(Analyzer, Provider, Source));
    }

    [Fact]
    public async Task ParamsElementsOnSeveralLinesKeepTheirLinesInTheCollection()
    {
        const string Source = Many + """
            public static class Make
            {
                public static Many It() => new Many(1, 2, 3,
                    4, // four
                    5);
            }
            """;
        const string Named = Many + """
            public static class Make
            {
                public static Many It() => new Many(A: 1, B: 2, C: 3,
                    D: [4, // four
                    5]);
            }
            """;

        Assert.Equal(Named, await CodeFix.FixedAsync(Analyzer, Provider, Source));
    }

    // As a collection expression, the elements would bind the ReadOnlySpan<int> constructor, a better match than int[].
    [Fact]
    public async Task AParamsArrayIsNamedAsAnArrayCreationWhereACollectionExpressionWouldBindAnotherConstructor()
    {
        const string Spanned =
            "public sealed record Spanned(int A, int B, int C, params int[] D)\n" +
            "{ public Spanned(int A, int B, int C, System.ReadOnlySpan<int> D) : this(A, B, C, -1) { } }\n";

        Assert.Equal(
            Spanned + Make + "new Spanned(A: 1, B: 2, C: 3, D: new int[] { 4, 5 })" + End,
            await CodeFix.FixedAsync(Analyzer, Provider, Spanned + Make + "new Spanned(1, 2, 3, 4, 5)" + End));
    }

    [Fact]
    public async Task AParamsArrayIsNamedAsAnArrayCreationWhichCSharpBefore12Reads()
    {
        const string Source = Many + Make + "new Many(1, 2, 3, 4, 5)" + End;

        Assert.Equal(
            Many + Make + "new Many(A: 1, B: 2, C: 3, D: new int[] { 4, 5 })" + End,
            await CodeFix.FixedAsync(Analyzer, Provider, Source, LanguageVersion.CSharp11));
    }

    [Fact]
    public async Task AParamsArrayOfATypeParameterIsNamedWithItsElements()
    {
        const string Pair = "public sealed record Pair<T>(T A, T B, T C, params T[] D);\n";
        const string Source = Pair + "public static class Make { public static object It<U>(U u) => new Pair<U>(u, u, u, u, u); }";

        Assert.Equal(
            Pair + "public static class Make { public static object It<U>(U u) => new Pair<U>(A: u, B: u, C: u, D: [u, u]); }",
            await CodeFix.FixedAsync(Analyzer, Provider, Source));
    }

    [Fact]
    public async Task AnInArgumentKeepsItsModifierAfterTheName()
    {
        const string Ins = "public sealed record Ins(int A, int B, int C, in int D);\n";
        const string Source = Ins + "public static class Make { public static object It(int four) => new Ins(1, 2, 3, in four); }";

        Assert.Equal(
            Ins + "public static class Make { public static object It(int four) => new Ins(A: 1, B: 2, C: 3, D: in four); }",
            await CodeFix.FixedAsync(Analyzer, Provider, Source));
    }

    // Named, the collection expression converts to both the params List<int> and the int[] of the other constructor,
    // which is ambiguous; by position, only the params constructor could take five arguments.
    [Fact]
    public async Task NoFixIsOfferedWhereTheNamedCallWouldNotBindTheSameConstructor()
    {
        const string Source =
            "public sealed record Bag(int A, int B, int C, params System.Collections.Generic.List<int> D)\n" +
            "{ public Bag(int A, int B, int C, int[] D) : this(A, B, C, -1) { } }\n" +
            Make + "new Bag(1, 2, 3, 4, 5)" + End;

        Assert.Empty(await CodeFix.ActionsAsync(Analyzer, Provider, Source));
    }

    [Fact]
    public async Task ARecordFromAnotherAssemblyIsNamedFromItsMetadata()
    {
        var library = CodeFix.Library("namespace Elsewhere; public sealed record Far(int North, int East, int South, int West);");
        const string Source = "public static class Make { public static object It() => new Elsewhere.Far(1, 2, 3, 4); }";

        Assert.Equal(
            "public static class Make { public static object It() => new Elsewhere.Far(North: 1, East: 2, South: 3, West: 4); }",
            await CodeFix.FixedAsync(Analyzer, Provider, Source, references: library));
    }

    [Fact]
    public async Task FixingAllInADocumentNamesACallNestedInAnotherCallsArgument()
    {
        const string Source = Wide + "public static class Make { public static Wide It() => new Wide(1, 2, 3, new Wide(5, 6, 7, 8).D); }";
        // Named, the line runs past 120 characters, so the outer call wraps, and the inner one then fits.
        const string Named = Wide + "public static class Make { public static Wide It() => new Wide(\n    A: 1,\n    B: 2,\n    C: 3,\n"
            + "    D: new Wide(A: 5, B: 6, C: 7, D: 8).D); }";

        Assert.Equal([Named], await CodeFix.FixedAllAsync(Analyzer, Provider, FixAllScope.Document, [Source]));
    }

    [Fact]
    public async Task FixingAllInADocumentNamesACallNestedInAParamsElement()
    {
        const string Source = Wide + Many + Make + "new Many(1, 2, 3, new Wide(1, 2, 3, 4).A, 5)" + End;
        // As above, the outer call wraps.
        const string Named = Wide + Many + Make + "new Many(\n    A: 1,\n    B: 2,\n    C: 3,\n    D: [new Wide(A: 1, B: 2, C: 3, D: 4).A, 5])" + End;

        Assert.Equal([Named], await CodeFix.FixedAllAsync(Analyzer, Provider, FixAllScope.Document, [Source]));
    }

    [Theory]
    [InlineData(FixAllScope.Project)]
    [InlineData(FixAllScope.Solution)]
    public async Task FixingAllInAProjectOrSolutionNamesTheCallsInEveryDocument(FixAllScope scope)
    {
        const string First = Wide + "public static class Make { public static Wide It() => new Wide(1, 2, 3, 4); }";
        const string Second = "public static class Again { public static Wide It() => new(1, 2, 3, 4); }";

        Assert.Equal(
            [
                Wide + "public static class Make { public static Wide It() => new Wide(A: 1, B: 2, C: 3, D: 4); }",
                "public static class Again { public static Wide It() => new(A: 1, B: 2, C: 3, D: 4); }",
            ],
            await CodeFix.FixedAllAsync(Analyzer, Provider, scope, [First, Second]));
    }

    [Fact]
    public async Task ANamedCallPastTheLineWidthIsWrappedOneArgumentToALine()
    {
        var record = "public sealed record Order(string Customer, string Product, int Quantity, decimal Price);\n";
        var call = "new Order(\"a customer with a long name\", \"a product with a long name\", 12, 3.5m)";
        var source = record + "public static class Make\n{\n    public static object It() =>\n        " + call + ";\n}\n";

        var expected = record + """
            public static class Make
            {
                public static object It() =>
                    new Order(
                        Customer: "a customer with a long name",
                        Product: "a product with a long name",
                        Quantity: 12,
                        Price: 3.5m);
            }

            """;
        Assert.Equal(expected, await CodeFix.FixedAsync(Analyzer, Provider, source));
    }

    [Fact]
    public async Task ACallThatFitsOrIsWrappedByHandStaysAsItIs()
    {
        var wrapped = "new Wide(\n        1,\n        2,\n        3,\n        4)";
        var named = "new Wide(\n        A: 1,\n        B: 2,\n        C: 3,\n        D: 4)";

        Assert.Equal(Wide + Make + named + End, await CodeFix.FixedAsync(Analyzer, Provider, Wide + Make + wrapped + End));
    }
}
