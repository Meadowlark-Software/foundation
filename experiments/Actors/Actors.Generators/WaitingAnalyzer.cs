using System.Collections.Concurrent;
using System.Collections.Generic;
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
/// It cannot tell who the other actor is, so it reports every wait but those in work given to the context's <c>Run</c>,
/// or in a method that only such work calls, beside which the actor goes on. A tell or a forward waits for nothing. Work can fail as a handler can, so what it asks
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
        context.RegisterSymbolStartAction(Start, SymbolKind.NamedType);
    }

    private static void Start(SymbolStartAnalysisContext context)
    {
        var actor = (INamedTypeSymbol)context.Symbol;
        if (!RoleFaces.IsActor(actor))
        {
            return;
        }

        var methods = new OwnMethods<Diagnostic>();
        var called = new ConcurrentBag<ISymbol>();
        context.RegisterOperationAction(
            found =>
            {
                if (Beside.CalledBy(found.Operation, actor) is not { } own)
                {
                    return;
                }

                called.Add(own.OriginalDefinition);
                if (Beside.Of(found.Operation) != Beside.Way.Run)
                {
                    methods.Calls(Beside.Enclosing(found.Operation, found.ContainingSymbol), own);
                }
            },
            OperationKind.Invocation,
            OperationKind.MethodReference,
            OperationKind.LocalReference);
        context.RegisterOperationAction(
            found =>
            {
                var call = (IInvocationOperation)found.Operation;
                var target = call.TargetMethod;
                if (RoleFaces.IsStateful(actor) && (Asked.IsRequest(call) || Asked.IsUnsavedDelivery(call)))
                {
                    // Not reported for waiting too, as it is not to wait but to send.
                    found.ReportDiagnostic(Diagnostic.Create(ActorDiagnostics.RiskyAsk, call.Syntax.GetLocation(), target.Name));
                }
                else if (Waits(target.ReducedFrom ?? target) && Beside.Of(call) != Beside.Way.Run)
                {
                    var method = Beside.Enclosing(call, found.ContainingSymbol);
                    if (!IsMarked(method) && !IsMarked(found.ContainingSymbol))
                    {
                        methods.Does(method, Diagnostic.Create(ActorDiagnostics.Waiting, call.Syntax.GetLocation(), target.Name));
                    }
                }
            },
            OperationKind.Invocation);
        context.RegisterSymbolEndAction(end =>
        {
            // Whatever is not known to be called only by work is taken to run in a handler.
            var known = new HashSet<ISymbol>(called, SymbolEqualityComparer.Default);
            var inHandlers = methods.ReachedFrom([.. methods.All.Where(method => !known.Contains(method) || MayBeCalledFromElsewhere(method))]);
            foreach (var each in methods.DoneIn(inHandlers))
            {
                end.ReportDiagnostic(each);
            }
        });
    }

    // An ask, a delivery, a tell that waits for room, or following, which never ends, whether the address's own method or a generated one.
    private static bool Waits(IMethodSymbol method) =>
        ActorTypes.IsAddress(method.IsExtensionMethod ? method.Parameters[0].Type : method.ContainingType)
        && method.ReturnType is INamedTypeSymbol { TypeArguments: { Length: 1 } results } returned
        && (returned.Name == "IAsyncEnumerable"
            || (returned.Name == "ValueTask" && (ActorTypes.Is(results[0], "AskOutcome") || ActorTypes.IsNamed(results[0], "DeliveryOutcome") || ActorTypes.IsNamed(results[0], "TellOutcome"))));

    // The generated code calls a handler, though it is private.
    private static bool MayBeCalledFromElsewhere(ISymbol method) =>
        method is IMethodSymbol { DeclaredAccessibility: not (Accessibility.Private or Accessibility.NotApplicable) } or IMethodSymbol { Name: "Handle" or RepliesReader.MethodName };

    private static bool IsMarked(ISymbol method) => method.GetAttributes().Any(attribute => ActorTypes.IsNamed(attribute.AttributeClass, "MayWaitAttribute"));
}
