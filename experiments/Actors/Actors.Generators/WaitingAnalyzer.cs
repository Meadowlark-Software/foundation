using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>
/// Reports an actor that waits for another, as two that wait for each other both stall, and one that keeps its state and
/// asks another to change, which its own failure would not undo.
/// </summary>
/// <remarks>
/// It cannot tell who the other actor is, so it reports every wait but those in work given to <c>IActorContext.Run</c>,
/// beside which the actor goes on. A tell or a forward waits for nothing. Work can fail as a handler can, so what it asks
/// must be a question too. A <c>Tell</c> is left alone, as a choice.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class WaitingAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.Waiting, ActorDiagnostics.RiskyAsk];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(
            static found =>
            {
                var call = (IInvocationOperation)found.Operation;
                var called = call.TargetMethod;
                if (ActorTypes.IsStateful(found.ContainingSymbol.ContainingType) && (Asked.IsRequest(call) || Asked.IsUnsavedDelivery(call)))
                {
                    // Not reported for waiting too, as it is not to wait but to send.
                    found.ReportDiagnostic(Diagnostic.Create(ActorDiagnostics.RiskyAsk, call.Syntax.GetLocation(), called.Name));
                }
                else if (Waits(called.ReducedFrom ?? called)
                    && ActorTypes.IsActor(found.ContainingSymbol.ContainingType)
                    && !found.ContainingSymbol.GetAttributes().Any(attribute => ActorTypes.IsNamed(attribute.AttributeClass, "MayWaitAttribute"))
                    && !IsInWork(found.Operation))
                {
                    found.ReportDiagnostic(Diagnostic.Create(ActorDiagnostics.Waiting, found.Operation.Syntax.GetLocation(), called.Name));
                }
            },
            OperationKind.Invocation);
    }

    // An ask, a delivery or a tell that waits for room, whether the address's own method or a generated one.
    private static bool Waits(IMethodSymbol method) =>
        (ActorTypes.Is(method.ContainingType, "IActorRef") || (method.IsExtensionMethod && ActorTypes.Is(method.Parameters[0].Type, "IActorRef")))
        && method.ReturnType is INamedTypeSymbol { Name: "ValueTask", TypeArguments: { Length: 1 } results }
        && (ActorTypes.Is(results[0], "AskOutcome") || ActorTypes.IsNamed(results[0], "DeliveryOutcome") || ActorTypes.IsNamed(results[0], "TellOutcome"));

    private static bool IsInWork(IOperation operation)
    {
        for (var each = operation; each is not null; each = each.Parent)
        {
            if (each is IArgumentOperation { Parent: IInvocationOperation call } && ActorTypes.IsRun(call.TargetMethod))
            {
                return true;
            }
        }

        return false;
    }
}
