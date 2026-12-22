using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers.Tests;

internal sealed class BuildProperties : AnalyzerConfigOptionsProvider
{
    private readonly Options _global;

    private readonly Options _files;

    public BuildProperties(IReadOnlyDictionary<string, string> properties)
        : this(properties, new Dictionary<string, string>())
    {
    }

    private BuildProperties(IReadOnlyDictionary<string, string> properties, IReadOnlyDictionary<string, string> editorConfig)
    {
        _global = new Options(properties.ToDictionary(pair => "build_property." + pair.Key, pair => pair.Value, StringComparer.Ordinal));
        _files = new Options(editorConfig.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal));
    }

    public static BuildProperties None { get; } = new(new Dictionary<string, string>());

    /// <summary>Creates properties with the options an .editorconfig section sets for every file, such as a size limit.</summary>
    public static BuildProperties EditorConfig(IReadOnlyDictionary<string, string> settings) => new(new Dictionary<string, string>(), settings);

    public override AnalyzerConfigOptions GlobalOptions => _global;

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _files;

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => Options.Empty;

    private sealed class Options : AnalyzerConfigOptions
    {
        private readonly Dictionary<string, string> _values;

        public Options(Dictionary<string, string> values)
        {
            _values = values;
        }

        public static Options Empty { get; } = new([]);

        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value) => _values.TryGetValue(key, out value);
    }
}
