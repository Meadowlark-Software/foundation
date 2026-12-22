using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reports a request sent with <c>IActorContext.Send</c> by an actor with no <c>HandleReply</c> for it.</summary>
/// <remarks>Its reply may be a refusal, which would go unnoticed. One that does not matter is ignored by an empty method.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LostReplyAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.LostReply];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(
            static found =>
            {
                var call = (IInvocationOperation)found.Operation;
                if (Asked.SentWithSend(call) is { } message
                    && ActorTypes.RepliesOf(message) is { Count: > 0 } replies
                    && found.ContainingSymbol.ContainingType is { } actor
                    && ActorTypes.IsActor(actor)
                    && !HandlesReplyTo(actor, message))
                {
                    found.ReportDiagnostic(Diagnostic.Create(
                        ActorDiagnostics.LostReply, call.Syntax.GetLocation(), message.Name, replies[0].ToMinimalDisplayString(call.SemanticModel!, call.Syntax.SpanStart))); // Not null for an operation being analyzed.
                }
            },
            OperationKind.Invocation);
    }

    // One that implements IReplyHandler by hand, with no such method, knows what it does.
    private static bool HandlesReplyTo(INamedTypeSymbol actor, ITypeSymbol request)
    {
        var methods = actor.GetMembers(RepliesReader.MethodName).OfType<IMethodSymbol>().ToList();
        return methods.Count == 0
            ? actor.AllInterfaces.Any(face => ActorTypes.Is(face, "IReplyHandler"))
            : methods.Any(method => SymbolEqualityComparer.Default.Equals(method.Parameters.FirstOrDefault()?.Type, request));
    }
}
