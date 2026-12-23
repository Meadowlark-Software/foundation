using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>
/// Reports a handler that both changes <c>State</c> and starts work with <c>Run</c>, or a timer with <c>Schedule</c>: a crash
/// leaves a state that waits for what never comes.
/// </summary>
/// <remarks>
/// An actor that also starts either in <c>OnSignal</c> is left alone, as it can start again there what its state still waits
/// for. So is work that only replies, whose asker is told, or asks again.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LostWorkAnalyzer : DiagnosticAnalyzer
{
    private enum Step
    {
        SetsState,
        Starts,
    }

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.LostWork];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolStartAction(Start, SymbolKind.NamedType);
    }

    private static void Start(SymbolStartAnalysisContext context)
    {
        var actor = (INamedTypeSymbol)context.Symbol;
        if (!ActorTypes.IsStateful(actor) || !ActorTypes.IsActor(actor))
        {
            return;
        }

        var methods = new OwnMethods<(Step Step, Location At, string With)>();
        context.RegisterOperationAction(
            found =>
            {
                if (((IAssignmentOperation)found.Operation).Target is IPropertyReferenceOperation { Property.Name: "State" } state && ActorTypes.IsThis(state.Instance))
                {
                    methods.Does(found.ContainingSymbol, (Step.SetsState, found.Operation.Syntax.GetLocation(), string.Empty));
                }
            },
            OperationKind.SimpleAssignment);
        context.RegisterOperationAction(
            found =>
            {
                var call = (IInvocationOperation)found.Operation;
                if (ActorTypes.IsSchedule(call.TargetMethod) || (ActorTypes.IsRun(call.TargetMethod) && !ActorTypes.Is(call.TargetMethod.Parameters[0].Type, "IReplyTo")))
                {
                    methods.Does(found.ContainingSymbol, (Step.Starts, call.Syntax.GetLocation(), call.TargetMethod.Name));
                }
                else if (ActorTypes.IsThis(call.Instance))
                {
                    methods.Calls(found.ContainingSymbol, call.TargetMethod);
                }
            },
            OperationKind.Invocation);
        context.RegisterSymbolEndAction(end =>
        {
            if (actor.GetMembers("OnSignal").Any(method => methods.DoneBy(method).Any(each => each.Step == Step.Starts)))
            {
                return;
            }

            var lost = actor.GetMembers("Handle").Concat(actor.GetMembers(RepliesReader.MethodName))
                .Select(methods.DoneBy)
                .Where(done => done.Any(each => each.Step == Step.SetsState))
                .SelectMany(done => done.Where(each => each.Step == Step.Starts))
                .Distinct();
            foreach (var each in lost)
            {
                end.ReportDiagnostic(Diagnostic.Create(
                    ActorDiagnostics.LostWork,
                    each.At,
                    each.With == "Schedule"
                        ? "starts a timer that a crash loses, which leaves the state waiting for it; use Remind, whose reminder is saved with the state"
                        : "starts work that a crash loses, which leaves the state waiting for it; send a message to an actor that does the work in its handler, or have OnSignal run what the state still waits for when the actor starts"));
            }
        });
    }
}
