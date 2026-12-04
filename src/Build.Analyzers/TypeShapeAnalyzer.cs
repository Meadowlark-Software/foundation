using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers;

/// <summary>
/// Reports a type over 800 lines or 20 methods, a class or struct whose constructor takes more than 6 parameters, and a
/// method or constructor over 150 lines.
/// </summary>
/// <remarks>
/// Measures each declaration, so the parts of a partial type are measured separately. Records are exempt from the
/// constructor limit, since their parameters are data, not dependencies.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypeShapeAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The diagnostic's ID.</summary>
    public const string DiagnosticId = "MF0004";

    /// <summary>Most lines in one type declaration.</summary>
    public const int MaxTypeLines = 800;

    /// <summary>Most methods declared in one type declaration.</summary>
    public const int MaxMethods = 20;

    /// <summary>Most parameters of a class's or struct's constructor, which are its dependencies.</summary>
    public const int MaxConstructorParameters = 6;

    /// <summary>Most lines in one method or constructor.</summary>
    public const int MaxMethodLines = 150;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Keep types and methods small",
        messageFormat: "'{0}' {1}; split it by responsibility",
        category: "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A type stays under 800 lines, 20 methods and 6 constructor dependencies, and a method under 150 "
            + "lines. Never build a dependency with new or make it optional to stay under.",
        helpLinkUri: HelpLink.To("size-limits"));

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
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

        var methods = type.Members.OfType<MethodDeclarationSyntax>().Count();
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

    private static void Report(SyntaxNodeAnalysisContext context, SyntaxToken identifier, string name, string breach) =>
        context.ReportDiagnostic(Diagnostic.Create(Rule, identifier.GetLocation(), name, breach));

    private static int Lines(SyntaxNode node)
    {
        var span = node.GetLocation().GetLineSpan();
        return span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
    }
}
