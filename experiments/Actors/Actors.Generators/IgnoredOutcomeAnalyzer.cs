using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reports an ask, a delivery, a <c>TellAsync</c> or a <c>CatchUpAsync</c> whose outcome nobody looks at, as none of them throws when it fails.</summary>
/// <remarks>A plain <c>Tell</c> is left alone: whoever uses it does not wait to know.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class IgnoredOutcomeAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.IgnoredOutcome];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(
            static found =>
            {
                var ignored = ((IExpressionStatementOperation)found.Operation).Operation;
                var isTask = ignored.Type is INamedTypeSymbol { Name: "Task" or "ValueTask", TypeArguments.Length: 1 };
                var outcome = isTask ? ((INamedTypeSymbol)ignored.Type!).TypeArguments[0] : ignored.Type; // Not null, as was just checked.

                // An assignment keeps it, or says with '_ =' that it does not matter.
                if (outcome is null || ignored is IAssignmentOperation || !(isTask || ignored is IAwaitOperation))
                {
                    return;
                }

                // Of several that are awaited together.
                outcome = outcome is IArrayTypeSymbol all ? all.ElementType : outcome;
                var isRequired = ActorTypes.Is(outcome, "AskOutcome") || ActorTypes.IsNamed(outcome, "CatchUpOutcome") || ActorTypes.IsNamed(outcome, "DeliveryOutcome");
                if (isRequired || ActorTypes.IsNamed(outcome, "TellOutcome"))
                {
                    found.ReportDiagnostic(Diagnostic.Create(
                        ActorDiagnostics.IgnoredOutcome, ignored.Syntax.GetLocation(), outcome.Name, isRequired ? "call Require() on it" : "look at it"));
                }
            },
            OperationKind.ExpressionStatement);
    }
}
