using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers;

/// <summary>
/// Reports a class named for being an implementation rather than for its mechanism, such as <c>PriceSourceImpl</c>, or
/// <c>DefaultPriceSource</c> implementing <c>IPriceSource</c>. Records, tests and libraries only tests use are skipped.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ImplementationNameAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The diagnostic's ID.</summary>
    public const string DiagnosticId = "MF0007";

    private const string Default = "Default";

    private static readonly string[] Suffixes = ["Impl", "Implementation"];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Name an implementation for its mechanism",
        messageFormat: "'{0}' is named for being an implementation; name it for how it works, as in HttpPriceSource",
        category: "Naming",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "An implementation's name says what sets it apart from the others its interface could have.",
        helpLinkUri: HelpLink.To("implementation-names"));

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (!TestCode.Contains(start.Options))
            {
                start.RegisterSymbolAction(Analyze, SymbolKind.NamedType);
            }
        });
    }

    private static void Analyze(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class || type.IsRecord || type.IsImplicitlyDeclared)
        {
            return;
        }

        var name = type.Name;
        var endsWithSuffix = Suffixes.Any(suffix => name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal));
        if (endsWithSuffix || IsDefaultOfItsInterface(type))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, type.Locations[0], name));
        }
    }

    // Only DefaultX implementing IX is named for being the implementation; a DefaultX on its own may name a concept.
    private static bool IsDefaultOfItsInterface(INamedTypeSymbol type)
    {
        var name = type.Name;
        if (name.Length <= Default.Length || !name.StartsWith(Default, StringComparison.Ordinal) || !char.IsUpper(name[Default.Length]))
        {
            return false;
        }

        var interfaceName = "I" + name.Substring(Default.Length);
        return type.AllInterfaces.Any(implemented => implemented.Name == interfaceName);
    }
}
