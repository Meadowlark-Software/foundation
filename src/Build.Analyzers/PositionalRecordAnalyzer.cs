using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PositionalRecordAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "MF0006";

    public const int MaxParameters = 3;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Keep positional records short",
        messageFormat: "'{0}' takes {1} positional parameters; the limit is 3, so give it required or init properties instead",
        category: "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Past three, positional arguments are read by position rather than name, and are easily swapped.",
        helpLinkUri: HelpLink.To("positional-records"));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.RecordDeclaration, SyntaxKind.RecordStructDeclaration);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var record = (RecordDeclarationSyntax)context.Node;
        var count = record.ParameterList?.Parameters.Count ?? 0;
        if (count > MaxParameters)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, record.Identifier.GetLocation(), record.Identifier.ValueText, count));
        }
    }
}
