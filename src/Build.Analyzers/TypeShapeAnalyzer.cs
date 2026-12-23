using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Meadowlark.Foundation.Build.Analyzers;

// Each part of a partial type is measured on its own. Records are exempt from the constructor limit, because their
// parameters are data, not dependencies. Test methods are exempt from the method limit, because a class with one test
// per behavior is long but clear; the line limit still applies, and helper methods still count. Each limit is its own
// rule, so it has its own severity and suppression. An .editorconfig section can raise or lower a limit for the files
// it covers. A ceiling lets one file exceed a limit, and MF0015 reports it when the code is smaller, so the excess only
// shrinks.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypeShapeAnalyzer : DiagnosticAnalyzer
{
    public const string TypeLinesId = "MF0011";

    public const string MethodsId = "MF0012";

    public const string ConstructorParametersId = "MF0013";

    public const string MethodLinesId = "MF0014";

    public const string LooseCeilingId = "MF0015";

    public const int MaxTypeLines = 800;

    public const int MaxMethods = 20;

    public const int MaxConstructorParameters = 6;

    public const int MaxMethodLines = 150;

    public const string MaxTypeLinesKey = "meadowlark_max_type_lines";

    public const string MaxMethodsKey = "meadowlark_max_methods";

    public const string MaxConstructorParametersKey = "meadowlark_max_constructor_parameters";

    public const string MaxMethodLinesKey = "meadowlark_max_method_lines";

    public const string TypeLinesCeilingKey = "meadowlark_type_lines_ceiling";

    public const string MethodsCeilingKey = "meadowlark_methods_ceiling";

    public const string ConstructorParametersCeilingKey = "meadowlark_constructor_parameters_ceiling";

    public const string MethodLinesCeilingKey = "meadowlark_method_lines_ceiling";

    private static readonly DiagnosticDescriptor TypeLinesRule = CreateRule(
        TypeLinesId,
        "Keep types short",
        "A type has at most 800 lines, or the number meadowlark_max_type_lines sets. Each part of a partial type is "
            + "measured on its own.");

    private static readonly DiagnosticDescriptor MethodsRule = CreateRule(
        MethodsId,
        "Limit the number of methods in a type",
        "A type has at most 20 methods, or the number meadowlark_max_methods sets. Methods with xUnit's [Fact], or an "
            + "attribute derived from it, such as [Theory], do not count.");

    private static readonly DiagnosticDescriptor ConstructorParametersRule = CreateRule(
        ConstructorParametersId,
        "Limit the number of constructor parameters",
        "A class or struct's constructor takes at most 6 parameters, or the number "
            + "meadowlark_max_constructor_parameters sets. Records are exempt, and a union's cases do not count. Do not "
            + "create a dependency with new or make it optional to stay within the limit.");

    private static readonly DiagnosticDescriptor MethodLinesRule = CreateRule(
        MethodLinesId, "Keep methods short", "A method has at most 150 lines, or the number meadowlark_max_method_lines sets.");

    private static readonly Shape TypeLines = new(
        TypeLinesRule,
        MaxTypeLinesKey,
        TypeLinesCeilingKey,
        MaxTypeLines,
        value => $"has {value} lines",
        value => $"its longest type has {value} lines");

    private static readonly Shape Methods = new(
        MethodsRule,
        MaxMethodsKey,
        MethodsCeilingKey,
        MaxMethods,
        value => $"has {value} methods",
        value => $"no type has more than {value} methods");

    private static readonly Shape ConstructorParameters = new(
        ConstructorParametersRule,
        MaxConstructorParametersKey,
        ConstructorParametersCeilingKey,
        MaxConstructorParameters,
        value => $"has a constructor with {value} parameters",
        value => $"its largest constructor takes {value} parameters");

    private static readonly Shape MethodLines = new(
        MethodLinesRule,
        MaxMethodLinesKey,
        MethodLinesCeilingKey,
        MaxMethodLines,
        value => $"has {value} lines",
        value => $"its longest method has {value} lines");

    private static readonly ImmutableArray<Shape> Shapes = [TypeLines, Methods, ConstructorParameters, MethodLines];

    private static readonly DiagnosticDescriptor LooseCeiling = new(
        LooseCeilingId,
        "Lower a size ceiling the code no longer needs",
        "This file's {0} is {1}, but {2}; {3}",
        category: "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A ceiling lets one file exceed a size limit, up to the ceiling. Lower it as the code shrinks, and "
            + "remove it when the code is within the limit. Set meadowlark_type_lines_ceiling, "
            + "meadowlark_methods_ceiling, meadowlark_constructor_parameters_ceiling, or "
            + "meadowlark_method_lines_ceiling in an .editorconfig section for that file alone. Prefer a ceiling to "
            + "suppressing a size rule, which lets the code keep growing. A limit or ceiling that is not a positive "
            + "whole number is ignored.",
        helpLinkUri: HelpLink.To("size-limits"));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [TypeLinesRule, MethodsRule, ConstructorParametersRule, MethodLinesRule, LooseCeiling];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSemanticModelAction(Analyze);
    }

    private static DiagnosticDescriptor CreateRule(string id, string title, string description) =>
        new(
            id,
            title,
            messageFormat: "'{0}' {1}; split it by responsibility",
            category: "Design",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: description,
            helpLinkUri: HelpLink.To("size-limits"));

    private static void Analyze(SemanticModelAnalysisContext context)
    {
        var tree = context.SemanticModel.SyntaxTree;
        var options = context.Options.AnalyzerConfigOptionsProvider.GetOptions(tree);
        var largest = Shapes.ToDictionary(shape => shape, _ => 0);
        var types = tree.GetRoot(context.CancellationToken).DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Where(type => type is not InterfaceDeclarationSyntax);

        foreach (var (shape, identifier, value) in types.SelectMany(type => Measure(context, type)))
        {
            largest[shape] = Math.Max(largest[shape], value);
            var limit = Value(options, shape.LimitKey) ?? shape.Standard;
            var ceiling = Value(options, shape.CeilingKey);
            if (value > Math.Max(limit, ceiling ?? 0))
            {
                var bound = ceiling > limit ? $"its ceiling is {ceiling}" : $"the limit is {limit}";
                context.ReportDiagnostic(Diagnostic.Create(
                    shape.Rule, identifier.GetLocation(), identifier.ValueText, $"{shape.Breach(value)}, but {bound}"));
            }
        }

        foreach (var shape in Shapes)
        {
            ReportLooseCeiling(context, options, shape, largest[shape]);
        }
    }

    private static IEnumerable<(Shape Shape, SyntaxToken Identifier, int Value)> Measure(
        SemanticModelAnalysisContext context, TypeDeclarationSyntax type)
    {
        yield return (TypeLines, type.Identifier, Lines(type));
        yield return (Methods, type.Identifier, type.Members.OfType<MethodDeclarationSyntax>()
            .Count(method => !IsTest(context.SemanticModel, method, context.CancellationToken)));

        if (type is not RecordDeclarationSyntax)
        {
            // The parser stores a union's cases as a parameter list, but they are alternatives, not parameters.
            var primary = type is UnionDeclarationSyntax ? null : type.ParameterList;
            var parameters = type.Members.OfType<ConstructorDeclarationSyntax>()
                .Select(constructor => constructor.ParameterList.Parameters.Count)
                .Concat([primary?.Parameters.Count ?? 0])
                .Max();
            yield return (ConstructorParameters, type.Identifier, parameters);
        }

        foreach (var method in type.Members.OfType<BaseMethodDeclarationSyntax>())
        {
            var identifier = method switch
            {
                MethodDeclarationSyntax named => named.Identifier,
                ConstructorDeclarationSyntax constructor => constructor.Identifier,
                _ => type.Identifier,
            };
            yield return (MethodLines, identifier, Lines(method));
        }
    }

    // Reported at the file's start, because a diagnostic cannot point into the .editorconfig that sets the ceiling.
    private static void ReportLooseCeiling(
        SemanticModelAnalysisContext context, AnalyzerConfigOptions options, Shape shape, int largest)
    {
        if (Value(options, shape.CeilingKey) is not { } ceiling || largest >= ceiling)
        {
            return;
        }

        var limit = Value(options, shape.LimitKey) ?? shape.Standard;
        var advice = largest > limit ? $"lower it to {largest}" : $"remove it, because the code is within the limit of {limit}";
        context.ReportDiagnostic(Diagnostic.Create(
            LooseCeiling,
            Location.Create(context.SemanticModel.SyntaxTree, new TextSpan(0, 0)),
            shape.CeilingKey,
            ceiling,
            shape.Largest(largest),
            advice));
    }

    // A value that is not a positive whole number is ignored, as the compiler ignores an unknown .editorconfig key.
    private static int? Value(AnalyzerConfigOptions options, string key) =>
        options.TryGetValue(key, out var text)
        && int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
        && value > 0
            ? value
            : null;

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

    private static int Lines(SyntaxNode node)
    {
        var span = node.GetLocation().GetLineSpan();
        return span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
    }

    // One size limit, with the text for a breach and for a file's largest value. A class, not a record, because the
    // analyzers target netstandard2.0.
    private sealed class Shape
    {
        public Shape(
            DiagnosticDescriptor rule,
            string limitKey,
            string ceilingKey,
            int standard,
            Func<int, string> breach,
            Func<int, string> largest)
        {
            Rule = rule;
            LimitKey = limitKey;
            CeilingKey = ceilingKey;
            Standard = standard;
            Breach = breach;
            Largest = largest;
        }

        public DiagnosticDescriptor Rule { get; }

        public string LimitKey { get; }

        public string CeilingKey { get; }

        public int Standard { get; }

        public Func<int, string> Breach { get; }

        public Func<int, string> Largest { get; }
    }
}
