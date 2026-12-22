using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reports a generated tell, such as <c>account.Deposit(10m)</c>, in an actor that keeps its state.</summary>
/// <remarks>It is the shortest thing to write, and there the wrong one. <c>Tell</c> itself is left alone, as a choice.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnsafeTellAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.UnsafeTell];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(
            static found =>
            {
                var called = ((IInvocationOperation)found.Operation).TargetMethod;
                if (IsShortTell(called.ReducedFrom ?? called) && ActorTypes.IsStateful(found.ContainingSymbol.ContainingType))
                {
                    found.ReportDiagnostic(Diagnostic.Create(ActorDiagnostics.UnsafeTell, found.Operation.Syntax.GetLocation(), called.Name));
                }
            },
            OperationKind.Invocation);
    }

    // A forward is not one: the asker times out if it is lost, and nothing is saved for it.
    private static bool IsShortTell(IMethodSymbol method) =>
        method.IsExtensionMethod
        && ActorTypes.IsNamed(method.ReturnType, "TellOutcome")
        && ActorTypes.Is(method.Parameters[0].Type, "IActorRef")
        && !method.Parameters.Any(parameter => ActorTypes.Is(parameter.Type, "IReplyTo"));
}
