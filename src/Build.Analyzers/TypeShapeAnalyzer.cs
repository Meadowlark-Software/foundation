using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers;

// Each declaration is measured, so the parts of a partial type are measured apart. Records are exempt from the
// constructor limit: their parameters are data, not dependencies. Tests are exempt from the method limit, since one test
// per behavior makes a long class that still reads clearly; the line limit bounds them, and their helpers still count.
// Each limit is its own rule, with its own severity and suppression, and its own threshold, which an .editorconfig
// section may raise or lower for the files it covers.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypeShapeAnalyzer : DiagnosticAnalyzer
{
    public const string TypeLinesId = "MF0011";

    public const string MethodsId = "MF0012";

    public const string ConstructorParametersId = "MF0013";

    public const string MethodLinesId = "MF0014";

    public const int MaxTypeLines = 800;

    public const int MaxMethods = 20;

    public const int MaxConstructorParameters = 6;

    public const int MaxMethodLines = 150;

    public const string MaxTypeLinesKey = "meadowlark_max_type_lines";

    public const string MaxMethodsKey = "meadowlark_max_methods";

    public const string MaxConstructorParametersKey = "meadowlark_max_constructor_parameters";

    public const string MaxMethodLinesKey = "meadowlark_max_method_lines";

    private static readonly DiagnosticDescriptor TypeLines = Rule(
        TypeLinesId, "Keep types short", "A type stays under 800 lines, or the lines meadowlark_max_type_lines sets.");

    private static readonly DiagnosticDescriptor Methods = Rule(
        MethodsId,
        "Keep types to a few methods",
        "A type has at most 20 methods other than tests, or the number meadowlark_max_methods sets.");

    private static readonly DiagnosticDescriptor ConstructorParameters = Rule(
        ConstructorParametersId,
        "Keep constructors to a few dependencies",
        "A class or struct's constructor takes at most 6 parameters, or the number meadowlark_max_constructor_parameters "
            + "sets. Never build a dependency with new or make it optional to stay under.");

    private static readonly DiagnosticDescriptor MethodLines = Rule(
        MethodLinesId, "Keep methods short", "A method stays under 150 lines, or the lines meadowlark_max_method_lines sets.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [TypeLines, Methods, ConstructorParameters, MethodLines];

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

    private static DiagnosticDescriptor Rule(string id, string title, string description) =>
        new(
            id,
            title,
            messageFormat: "'{0}' {1}; split it by responsibility",
            category: "Design",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: description,
            helpLinkUri: HelpLink.To("size-limits"));

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var type = (TypeDeclarationSyntax)context.Node;
        var name = type.Identifier.ValueText;
        var options = context.Options.AnalyzerConfigOptionsProvider.GetOptions(type.SyntaxTree);

        var lines = Lines(type);
        var maxTypeLines = Limit(options, MaxTypeLinesKey, MaxTypeLines);
        if (lines > maxTypeLines)
        {
            Report(context, TypeLines, type.Identifier, name, $"has {lines} lines; the limit is {maxTypeLines}");
        }

        var methods = type.Members.OfType<MethodDeclarationSyntax>()
            .Count(method => !IsTest(context.SemanticModel, method, context.CancellationToken));
        var maxMethods = Limit(options, MaxMethodsKey, MaxMethods);
        if (methods > maxMethods)
        {
            Report(context, Methods, type.Identifier, name, $"has {methods} methods; the limit is {maxMethods}");
        }

        if (type is not RecordDeclarationSyntax)
        {
            var parameters = type.Members.OfType<ConstructorDeclarationSyntax>()
                .Select(constructor => constructor.ParameterList.Parameters.Count)
                .Concat([type.ParameterList?.Parameters.Count ?? 0])
                .Max();
            var maxParameters = Limit(options, MaxConstructorParametersKey, MaxConstructorParameters);
            if (parameters > maxParameters)
            {
                Report(
                    context,
                    ConstructorParameters,
                    type.Identifier,
                    name,
                    $"has a constructor with {parameters} parameters; the limit is {maxParameters}");
            }
        }

        var maxMethodLines = Limit(options, MaxMethodLinesKey, MaxMethodLines);
        foreach (var method in type.Members.OfType<BaseMethodDeclarationSyntax>())
        {
            var methodLines = Lines(method);
            if (methodLines > maxMethodLines)
            {
                var methodName = method switch
                {
                    MethodDeclarationSyntax named => named.Identifier,
                    ConstructorDeclarationSyntax constructor => constructor.Identifier,
                    _ => type.Identifier,
                };
                Report(context, MethodLines, methodName, methodName.ValueText, $"has {methodLines} lines; the limit is {maxMethodLines}");
            }
        }
    }

    // A value that is not a positive whole number is ignored rather than reported, as the compiler ignores an
    // .editorconfig key it does not know.
    private static int Limit(AnalyzerConfigOptions options, string key, int standard) =>
        options.TryGetValue(key, out var value)
        && int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var limit)
        && limit > 0
            ? limit
            : standard;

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

    private static void Report(
        SyntaxNodeAnalysisContext context, DiagnosticDescriptor rule, SyntaxToken identifier, string name, string breach) =>
        context.ReportDiagnostic(Diagnostic.Create(rule, identifier.GetLocation(), name, breach));

    private static int Lines(SyntaxNode node)
    {
        var span = node.GetLocation().GetLineSpan();
        return span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
    }
}
