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
        title: "Store dependencies in private readonly fields",
        messageFormat: "'{0}' uses its primary constructor parameter '{1}' as state; store it in a private readonly field that a regular constructor sets",
        category: "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A primary constructor parameter can be reassigned and is not a field, so it hides state. Use "
            + "primary constructors only for records and to pass arguments to a base constructor. Test code is not "
            + "reported. The code fix moves each parameter that members use into a private readonly _camelCase field, "
            + "or reuses a field already initialized with it. The field is not readonly if something assigns the "
            + "parameter. An initializer that reads a parameter moves into the constructor, where it runs after the "
            + "base constructor instead of before it. The fix rewrites every part of a partial class, moves the class's "
            + "<param> docs to the constructor, keeps the names of tuple elements and anonymous type members, and "
            + "replaces nameof of a parameter with a string. It does not convert a class that already has a member "
            + "with a new field's name. To convert every class, run dotnet format analyzers --diagnostics MF0008.",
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
