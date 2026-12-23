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
/// for. So is work that only replies, whose asker is told, or asks again, and
/// what one call of the handler never does together with a change.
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

        var methods = new OwnMethods<(Step Step, SyntaxNode At, string With)>();
        context.RegisterOperationAction(
            found =>
            {
                if (((IAssignmentOperation)found.Operation).Target is IPropertyReferenceOperation { Property.Name: "State" } state && ActorTypes.IsThis(state.Instance))
                {
                    methods.Does(found.ContainingSymbol, (Step.SetsState, found.Operation.Syntax, string.Empty));
                }
            },
            OperationKind.SimpleAssignment);
        context.RegisterOperationAction(
            found =>
            {
                var call = (IInvocationOperation)found.Operation;
                if (ActorTypes.IsSchedule(call.TargetMethod) || (ActorTypes.IsRun(call.TargetMethod) && !ActorTypes.Is(call.TargetMethod.Parameters[0].Type, "IReplyTo")))
                {
                    if (!found.ContainingSymbol.GetAttributes().Any(attribute => ActorTypes.IsNamed(attribute.AttributeClass, "MayLoseAttribute")))
                    {
                        methods.Does(found.ContainingSymbol, (Step.Starts, call.Syntax, call.TargetMethod.Name));
                    }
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
                .SelectMany(done => done.Where(each => each.Step == Step.Starts && done.Any(set => set.Step == Step.SetsState && !Paths.AreExclusive(set.At, each.At))))
                .Distinct();
            foreach (var each in lost)
            {
                end.ReportDiagnostic(Diagnostic.Create(
                    ActorDiagnostics.LostWork,
                    each.At.GetLocation(),
                    each.With == "Schedule"
                        ? "starts a timer that a crash loses, which leaves the state waiting for it; use Remind, whose reminder is saved with the state, or mark the method that starts it [MayLose] if the state does not wait for it"
                        : "starts work that a crash loses, which leaves the state waiting for it; send a message to an actor that does the work in its handler, or have OnSignal run what the state still waits for when the actor starts, or mark the method that starts it [MayLose] if the state does not wait for it"));
            }
        });
    }
}
