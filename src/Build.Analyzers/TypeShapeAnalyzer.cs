using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers;

// Each declaration is measured, so the parts of a partial type are measured apart. Records are exempt from the
// constructor limit: their parameters are data, not dependencies. Tests are exempt from the method limit, since one test
// per behavior makes a long class that still reads clearly; the line limit bounds them, and their helpers still count.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypeShapeAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "MF0004";

    public const int MaxTypeLines = 800;

    public const int MaxMethods = 20;

    public const int MaxConstructorParameters = 6;

    public const int MaxMethodLines = 150;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Keep types and methods small",
        messageFormat: "'{0}' {1}; split it by responsibility",
        category: "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A type stays under 800 lines, 20 methods other than tests and 6 constructor dependencies, and a "
            + "method under 150 lines. Never build a dependency with new or make it optional to stay under.",
        helpLinkUri: HelpLink.To("size-limits"));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            Analyze,
            SyntaxKind.ClassDeclaration,
            SyntaxKind.StructDeclaration,
            SyntaxKind.RecordDeclaration,
            SyntaxKind.RecordStructDeclaration);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var type = (TypeDeclarationSyntax)context.Node;
        var name = type.Identifier.ValueText;

        var lines = Lines(type);
        if (lines > MaxTypeLines)
        {
            Report(context, type.Identifier, name, $"has {lines} lines; the limit is {MaxTypeLines}");
        }

        var methods = type.Members.OfType<MethodDeclarationSyntax>()
            .Count(method => !IsTest(context.SemanticModel, method, context.CancellationToken));
        if (methods > MaxMethods)
        {
            Report(context, type.Identifier, name, $"has {methods} methods; the limit is {MaxMethods}");
        }

        if (type is not RecordDeclarationSyntax)
        {
            var parameters = type.Members.OfType<ConstructorDeclarationSyntax>()
                .Select(constructor => constructor.ParameterList.Parameters.Count)
                .Concat([type.ParameterList?.Parameters.Count ?? 0])
                .Max();
            if (parameters > MaxConstructorParameters)
            {
                Report(
                    context, type.Identifier, name, $"has a constructor with {parameters} parameters; the limit is {MaxConstructorParameters}");
            }
        }

        foreach (var method in type.Members.OfType<BaseMethodDeclarationSyntax>())
        {
            var methodLines = Lines(method);
            if (methodLines > MaxMethodLines)
            {
                var methodName = method switch
                {
                    MethodDeclarationSyntax named => named.Identifier,
                    ConstructorDeclarationSyntax constructor => constructor.Identifier,
                    _ => type.Identifier,
                };
                Report(context, methodName, methodName.ValueText, $"has {methodLines} lines; the limit is {MaxMethodLines}");
            }
        }
    }

    // A test is a method with xUnit's Fact attribute or one derived from it, as Theory is.
    private static bool IsTest(SemanticModel model, MethodDeclarationSyntax method, CancellationToken cancellationToken) =>
        method.AttributeLists.Count > 0
        && model.GetDeclaredSymbol(method, cancellationToken) is { } symbol
        && symbol.GetAttributes().Any(attribute => DerivesFromFact(attribute.AttributeClass));

    private static bool DerivesFromFact(INamedTypeSymbol? type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current is { Name: "FactAttribute", ContainingNamespace: { Name: "Xunit", ContainingNamespace.IsGlobalNamespace: true } })
            {
                return true;
            }
        }

        return false;
    }

    private static void Report(SyntaxNodeAnalysisContext context, SyntaxToken identifier, string name, string breach) =>
        context.ReportDiagnostic(Diagnostic.Create(Rule, identifier.GetLocation(), name, breach));

    private static int Lines(SyntaxNode node)
    {
        var span = node.GetLocation().GetLineSpan();
        return span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
    }
}
