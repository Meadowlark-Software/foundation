using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>
/// Reports what goes on beside an actor's handlers and uses the actor: work given to the context's <c>Run</c>, and a task that
/// nobody awaits.
/// </summary>
/// <remarks>
/// What the actor was constructed with and never changes, such as a client in a readonly field, is safe to use. It follows the
/// class's own methods and local functions, but not those of another.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SharedWithWorkAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.SharedWithWork, ActorDiagnostics.Unawaited];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolStartAction(Start, SymbolKind.NamedType);
    }

    private static void Start(SymbolStartAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        var isActor = RoleFaces.IsActor(type);
        var methods = new OwnMethods<(int At, string Name)>();
        var beside = new ConcurrentBag<(ISymbol Called, Beside.Way Way, Location At)>();
        context.RegisterOperationAction(
            found =>
            {
                var way = Beside.Of(found.Operation);
                if (way == Beside.Way.Unawaited && !isActor)
                {
                    return;
                }

                if (Shared(found.Operation, type) is { } name)
                {
                    if (way == Beside.Way.None)
                    {
                        methods.Does(Beside.Enclosing(found.Operation, found.ContainingSymbol), (found.Operation.Syntax.SpanStart, name));
                    }
                    else
                    {
                        found.ReportDiagnostic(Diagnostic.Create(RuleFor(way), found.Operation.Syntax.GetLocation(), Text(way, name)));
                    }
                }

                if (Beside.CalledBy(found.Operation, type) is { } called)
                {
                    if (way == Beside.Way.None)
                    {
                        methods.Calls(Beside.Enclosing(found.Operation, found.ContainingSymbol), called);
                    }
                    else
                    {
                        beside.Add((called, way, found.Operation.Syntax.GetLocation()));
                    }
                }
            },
            OperationKind.InstanceReference,
            OperationKind.Invocation,
            OperationKind.MethodReference,
            OperationKind.LocalReference);
        if (isActor)
        {
            context.RegisterOperationAction(ReportAsyncVoid, OperationKind.AnonymousFunction, OperationKind.LocalFunction);
        }

        context.RegisterSymbolEndAction(end =>
        {
            foreach (var (called, way, at) in beside)
            {
                if (methods.DoneBy(called).OrderBy(used => used.At).Select(used => used.Name).FirstOrDefault() is { } name)
                {
                    end.ReportDiagnostic(Diagnostic.Create(RuleFor(way), at, Text(way, $"{name}', through '{called.Name}")));
                }
            }

            // The generator reports a handler.
            foreach (var method in type.GetMembers().OfType<IMethodSymbol>()
                .Where(method => isActor && method is { IsAsync: true, ReturnsVoid: true, Name: not ("Handle" or RepliesReader.MethodName) }))
            {
                end.ReportDiagnostic(Diagnostic.Create(ActorDiagnostics.Unawaited, method.Locations[0], AsyncVoid(method.Name)));
            }
        });
    }

    private static void ReportAsyncVoid(OperationAnalysisContext found)
    {
        var (method, name) = found.Operation is ILocalFunctionOperation local ? (local.Symbol, local.Symbol.Name) : (((IAnonymousFunctionOperation)found.Operation).Symbol, "This");
        if (method is { IsAsync: true, ReturnsVoid: true })
        {
            found.ReportDiagnostic(Diagnostic.Create(ActorDiagnostics.Unawaited, found.Operation.Syntax.GetLocation(), AsyncVoid(name)));
        }
    }

    private static DiagnosticDescriptor RuleFor(Beside.Way way) => way == Beside.Way.Run ? ActorDiagnostics.SharedWithWork : ActorDiagnostics.Unawaited;

    private static string Text(Beside.Way way, string name) =>
        way == Beside.Way.Run ? name : $"Nobody awaits this, so it goes on after the handler is done, while it uses '{name}', whose changes may then not be saved, or clash with those of the next message";

    private static string AsyncVoid(string name) =>
        $"'{name}' is async, but returns void, so its message counts as handled while it still runs, and what it throws ends the process";

    /// <returns>What an operation uses that only a handler may, or <see langword="null"/>.</returns>
    private static string? Shared(IOperation used, INamedTypeSymbol type) => used switch
    {
        // The context is for the handler it was given to; its clock, token and address are safe anywhere.
        IInvocationOperation call when ActorTypes.IsContext(call.TargetMethod.ContainingType) || ActorTypes.Is(call.TargetMethod.ContainingType, "ISendTo") => call.TargetMethod.Name,
        IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance } => used.Parent switch
        {
            // Its own methods are followed instead.
            IMethodReferenceOperation reference when reference.Instance == used && Beside.CalledBy(reference, type) is not null => null,
            IInvocationOperation call when call.Instance == used && Beside.CalledBy(call, type) is not null => null,
            IMemberReferenceOperation member when member.Instance == used =>
                Mutability.IsSafeToShare(member.Member) ? null : member.Member.Name,
            IInvocationOperation call when call.Instance == used => call.TargetMethod.Name,
            _ => "this",
        },
        _ => null,
    };
}
