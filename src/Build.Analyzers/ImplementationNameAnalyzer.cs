using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ImplementationNameAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "MF0007";

    private const string Default = "Default";

    private static readonly string[] Suffixes = ["Impl", "Implementation"];

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Name implementations for how they work",
        messageFormat: "The name '{0}' says only that the class is an implementation; name it for how it works, such as HttpPriceSource",
        category: "Naming",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Name an implementation for what distinguishes it from other implementations of its interface, such "
            + "as HttpPriceSource or CachedPriceSource. A class whose name ends in Impl or Implementation, or a DefaultX "
            + "that implements IX, is reported. Records, test code, and a DefaultX that does not implement IX are not.",
        helpLinkUri: HelpLink.To("implementation-names"));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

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

    // A DefaultX that does not implement IX may name a concept.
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
