using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers;

// The Build package makes both MSBuild properties visible to the compiler.
internal static class TestCode
{
    public static bool Contains(AnalyzerOptions options) =>
        IsTrue(options, "build_property.IsTestProject") || IsTrue(options, "build_property.IsTestSupportProject");

    private static bool IsTrue(AnalyzerOptions options, string key) =>
        options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue(key, out var value)
        && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
}
