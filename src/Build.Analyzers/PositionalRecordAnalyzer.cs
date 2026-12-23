using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Build.Analyzers;

/// <summary>
/// Represents an analyzer that reports a call that passes an argument by position to a positional record with more than
/// three parameters.
/// </summary>
/// <remarks>
/// The call is reported rather than the declaration, because a long record is harmless if every call names its
/// arguments. A constructor is positional if each of its parameters has a property of the same name, which also
/// recognizes a record from another assembly.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PositionalRecordAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "MF0006";

    public const int MaxParameters = 3;

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Name the arguments of a long positional record",
        messageFormat: "'{0}' takes {1} positional parameters; name every argument when there are more than 3",
        category: "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "More than three positional arguments are easily swapped. Name every argument, or give the record "
            + "required or init properties. The declaration is not reported. The code fix names each argument. It turns "
            + "the arguments of an expanded params parameter into a collection expression, or into an array creation "
            + "before C# 12 or where a collection expression would bind another constructor. A call that naming "
            + "would bind to another constructor, or stop from compiling, does not change and is still reported. A "
            + "one-line call that would exceed max_line_length (120 if unset) is wrapped, one argument per line. To fix "
            + "every call, run dotnet format analyzers --diagnostics MF0006.",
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
