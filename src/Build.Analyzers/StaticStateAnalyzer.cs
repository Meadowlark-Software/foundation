using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StaticStateAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "MF0009";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Hold no mutable static state",
        messageFormat: "'{0}' is static state that can change; make it readonly, or move it into an instance the container owns",
        category: "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A static member is a pure function, a registration extension method or a readonly lookup table, "
            + "so no test or request sees another's changes. A static field that is neither const nor readonly, and a "
            + "static property with a setter, are reported, outside test code.",
        helpLinkUri: HelpLink.To("static-state"));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (!TestCode.Contains(start.Options))
            {
                start.RegisterSymbolAction(Analyze, SymbolKind.Field, SymbolKind.Property);
            }
        });
    }

    private static void Analyze(SymbolAnalysisContext context)
    {
        var mutable = context.Symbol switch
        {
            IFieldSymbol field => field.IsStatic && !field.IsConst && !field.IsReadOnly && !field.IsImplicitlyDeclared,
            IPropertySymbol property => property.IsStatic && property.SetMethod is { IsInitOnly: false },
            _ => false,
        };
        if (mutable)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, context.Symbol.Locations[0], context.Symbol.Name));
        }
    }
}
