using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>
/// Reports a handler that both changes <c>State</c> and starts work with <c>Run</c>: a crash leaves a state that waits for
/// work that nobody does.
/// </summary>
/// <remarks>
/// An actor that also runs work in <c>OnSignal</c> is left alone, as it can start again there what its state still waits
/// for. So is work that only replies, whose asker is told, or asks again.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LostWorkAnalyzer : DiagnosticAnalyzer
{
    private enum Step
    {
        SetsState,
        Runs,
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

        var methods = new OwnMethods<(Step Step, Location At)>();
        context.RegisterOperationAction(
            found =>
            {
                if (((IAssignmentOperation)found.Operation).Target is IPropertyReferenceOperation { Property.Name: "State" } state && ActorTypes.IsThis(state.Instance))
                {
                    methods.Does(found.ContainingSymbol, (Step.SetsState, found.Operation.Syntax.GetLocation()));
                }
            },
            OperationKind.SimpleAssignment);
        context.RegisterOperationAction(
            found =>
            {
                var call = (IInvocationOperation)found.Operation;
                if (ActorTypes.IsRun(call.TargetMethod) && !ActorTypes.Is(call.TargetMethod.Parameters[0].Type, "IReplyTo"))
                {
                    methods.Does(found.ContainingSymbol, (Step.Runs, call.Syntax.GetLocation()));
                }
                else if (ActorTypes.IsThis(call.Instance))
                {
                    methods.Calls(found.ContainingSymbol, call.TargetMethod);
                }
            },
            OperationKind.Invocation);
        context.RegisterSymbolEndAction(end =>
        {
            if (actor.GetMembers("OnSignal").Any(method => methods.DoneBy(method).Any(each => each.Step == Step.Runs)))
            {
                return;
            }

            var lost = actor.GetMembers("Handle").Concat(actor.GetMembers(RepliesReader.MethodName))
                .Select(methods.DoneBy)
                .Where(done => done.Any(each => each.Step == Step.SetsState))
                .SelectMany(done => done.Where(each => each.Step == Step.Runs))
                .Select(each => each.At)
                .Distinct();
            foreach (var at in lost)
            {
                end.ReportDiagnostic(Diagnostic.Create(ActorDiagnostics.LostWork, at));
            }
        });
    }
}
