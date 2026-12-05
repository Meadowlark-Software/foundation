using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PrimaryConstructorAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "MF0008";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Take dependencies into private readonly fields",
        messageFormat: "'{0}' uses its primary constructor parameter '{1}' as state; take it through a constructor into a private readonly field",
        category: "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A primary constructor parameter can be reassigned and is not a field, so it hides state. Primary "
            + "constructors are for records and for constructors that only pass arguments to a base.",
        helpLinkUri: HelpLink.To("primary-constructors"));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (!TestCode.Contains(start.Options))
            {
                start.RegisterSyntaxNodeAction(Analyze, SyntaxKind.ClassDeclaration);
            }
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var type = (ClassDeclarationSyntax)context.Node;
        if (type.ParameterList is not { Parameters.Count: > 0 } parameters)
        {
            return;
        }

        var parameterSymbols = parameters.Parameters
            .Select(parameter => context.SemanticModel.GetDeclaredSymbol(parameter, context.CancellationToken))
            .OfType<IParameterSymbol>()
            .ToImmutableHashSet<IParameterSymbol>(SymbolEqualityComparer.Default);
        var used = type.Members
            .SelectMany(member => member.DescendantNodes())
            .OfType<IdentifierNameSyntax>()
            .Select(name => context.SemanticModel.GetSymbolInfo(name, context.CancellationToken).Symbol)
            .OfType<IParameterSymbol>()
            .FirstOrDefault(parameterSymbols.Contains);
        if (used is not null)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, type.Identifier.GetLocation(), type.Identifier.ValueText, used.Name));
        }
    }
}
