using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Actors.Generators.Tests;

/// <summary>The build's properties, of which the generator reads only whether a build server runs it.</summary>
internal sealed class BuildOptions : AnalyzerConfigOptionsProvider
{
    private readonly Options _options;

    public BuildOptions(bool isServer)
    {
        _options = new Options(isServer);
    }

    public override AnalyzerConfigOptions GlobalOptions => _options;

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _options;

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _options;

    private sealed class Options : AnalyzerConfigOptions
    {
        private readonly bool _isServer;

        public Options(bool isServer)
        {
            _isServer = isServer;
        }

        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
        {
            value = _isServer && key == "build_property.ContinuousIntegrationBuild" ? "true" : null;
            return value is not null;
        }
    }
}
