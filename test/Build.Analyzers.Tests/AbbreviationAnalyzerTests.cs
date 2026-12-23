using System.Globalization;

namespace Meadowlark.Foundation.Build.Analyzers.Tests;

public sealed class AbbreviationAnalyzerTests
{
    private static readonly AbbreviationAnalyzer Analyzer = new();

    [Fact]
    public async Task AnAbbreviationBeforeAWordIsReportedWithTheWordToWriteInstead()
    {
        var diagnostics = await Snippet.DiagnosticsAsync(Analyzer, "public sealed class IOChannel { }");

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(AbbreviationAnalyzer.DiagnosticId, diagnostic.Id);
        Assert.Equal(
            "'IOChannel' writes the abbreviation 'IO' in capitals; write it as a word, 'Io'",
            diagnostic.GetMessage(CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("public static class Links { public static void ParseURL() { } }", "ParseURL")]
    [InlineData("public static class Text { public const int MaxUTF8Length = 4; }", "MaxUTF8Length")]
    [InlineData("public static class Files { public static void ThrowsAnIOExceptionWhenFull() { } }", "ThrowsAnIOExceptionWhenFull")]
    public async Task AnAbbreviationAtTheEndBeforeADigitOrInsideANameIsReported(string source, string name) =>
        Assert.Equal([name], await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [InlineData("public static class Files { public static void CreatingADirectoryUnderAFileFails() { } }")]
    [InlineData("public static class Files { public static void ThrowsIoException() { } }")]
    [InlineData("public interface IFileSystem { }")]
    [InlineData("public sealed class Map<TKey, TValue> { }")]
    [InlineData("public static class Text { public const int MaxUtf8Length = 4; }")]
    [InlineData("public sealed class AP2Factory { }")]
    public async Task SingleLetterWordsAndAbbreviationsWrittenAsWordsAreNotReported(string source) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, source));

    [Fact]
    public async Task TheIOfAnInterfaceIsAPrefixNotPartOfAnAbbreviation()
    {
        var diagnostic = Assert.Single(await Snippet.DiagnosticsAsync(Analyzer, "public interface IIOChannel { }"));

        Assert.Contains("the abbreviation 'IO' in capitals", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryKindOfDeclaredNameIsChecked()
    {
        const string Source = """
            using System;
            using System.Collections.Generic;

            public delegate void OnURL();
            public enum Kind { XMLFile }
            public record struct PointXY(int AtX);
            public sealed class Holder<TIOValue>
            {
                private readonly int _rawURL = 0;
                public int SizeKB { get; set; }
                public event Action? LoadedURL;
                public int Read(int rawID, object value, List<int> list)
                {
                    int localID = _rawURL;
                    void PrintURL() { }
                    foreach (var itemID in list) { }
                    try { } catch (Exception errorIO) { }
                    if (value is string textID) { }
                    Func<int, int> twice = numberID => numberID * 2;
                    PrintURL();
                    LoadedURL?.Invoke();
                    return localID;
                }
            }
            """;

        Assert.Equal(
            ["OnURL", "XMLFile", "PointXY", "TIOValue", "_rawURL", "SizeKB", "LoadedURL", "rawID", "localID", "PrintURL",
                "itemID", "errorIO", "textID", "numberID"],
            await Snippet.ReportedTextAsync(Analyzer, Source));
    }

    // Union names were once not checked.
    [Fact]
    public async Task AUnionIsReportedForItsOwnNamesButNotForTheNamesOfItsCases()
    {
        const string Source = """
            public union IOMessage<TIOValue>(string, System.IO.IOException, TIOValue) { public void ReadXML() { } }
            public union ReadResult(string, System.IO.IOException);
            """;

        Assert.Equal(["IOMessage", "TIOValue", "ReadXML"], await Snippet.ReportedTextAsync(Analyzer, Source));
    }

    [Fact]
    public async Task AnOverrideAndAnInterfaceImplementationAreReportedOnlyWhereTheirNamesAreDeclared()
    {
        const string Source = """
            public interface ILoader { void LoadURL(string rawURL); }
            public abstract class Reader { public abstract void ReadXML(int sizeKB); }
            public sealed class Both : Reader, ILoader
            {
                public void LoadURL(string rawURL) { }
                public override void ReadXML(int sizeKB) { }
            }
            """;

        Assert.Equal(["LoadURL", "rawURL", "ReadXML", "sizeKB"], await Snippet.ReportedTextAsync(Analyzer, Source));
    }
}
