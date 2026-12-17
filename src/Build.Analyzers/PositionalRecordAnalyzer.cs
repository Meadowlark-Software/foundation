using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Build.Analyzers;

/// <summary>
/// Reports a positional record of more than three parameters built with an argument passed by position.
/// </summary>
/// <remarks>
/// The harm of a long positional record is at the call: past three, an argument read by position is easily swapped with
/// its neighbor. Its declaration is harmless where every call names its arguments, so the call is what is reported. A
/// record's positional constructor is told by its parameters, each of which has a property of the same name, so a record
/// from another assembly is recognized too.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PositionalRecordAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "MF0006";

    public const int MaxParameters = 3;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Name the arguments of a long positional record",
        messageFormat: "'{0}' takes {1} positional parameters; past 3, name every argument",
        category: "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Past three, positional arguments are read by position rather than name, and are easily swapped. "
            + "Name every argument, or give the record required or init properties; the declaration is not reported. "
            + "The code fix names each argument. The arguments of an expanded params parameter become one collection "
            + "expression, or an array creation where a collection expression would bind another constructor or "
            + "before C# 12. A call whose binding naming would change, or that would stop compiling, is left as it "
            + "is and still reported. A call that was on one line and would exceed max_line_length (120 if unset) "
            + "is wrapped one argument per line. dotnet format analyzers --diagnostics MF0006 fixes every call.",
        helpLinkUri: HelpLink.To("positional-records"));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.ObjectCreation);
    }

    private static void Analyze(OperationAnalysisContext context)
    {
        var creation = (IObjectCreationOperation)context.Operation;
        if (creation.Constructor is not { } constructor
            || !constructor.ContainingType.IsRecord
            || constructor.Parameters.Length <= MaxParameters
            || !IsPositional(constructor)
            || creation.Syntax is not BaseObjectCreationExpressionSyntax { ArgumentList: { } arguments } syntax
            || arguments.Arguments.All(argument => argument.NameColon is not null))
        {
            return;
        }

        var location = syntax is ObjectCreationExpressionSyntax { Type: var type } ? type.GetLocation() : syntax.NewKeyword.GetLocation();
        context.ReportDiagnostic(Diagnostic.Create(Rule, location, constructor.ContainingType.Name, constructor.Parameters.Length));
    }

    private static bool IsPositional(IMethodSymbol constructor) =>
        constructor.Parameters.All(parameter => constructor.ContainingType
            .GetMembers(parameter.Name)
            .Any(member => member is IPropertySymbol { IsStatic: false }));
}
