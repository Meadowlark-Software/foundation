using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reports an actor that keeps its state and may change it by the answer of one that is given events, which lags behind them.</summary>
/// <remarks>
/// Such an actor is known by its protocol, which has a union of events as a case. An answer that goes to who asked, by a forward or
/// <c>Run</c>, is theirs to judge, and the handler of a question changes nothing.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LaggingAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.Lagging];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(
            static found =>
            {
                var call = (IInvocationOperation)found.Operation;
                if (Asked.AskedForAnswer(call) is INamedTypeSymbol { IsUnion: true } protocol
                    && protocol.UnionCaseTypes.FirstOrDefault(each => ActorTypes.StreamOf(each) is not null) is { } events
                    && ActorTypes.IsStateful(found.ContainingSymbol.ContainingType)
                    && !IsHarmlessIn(found.ContainingSymbol)
                    && !IsForAsker(call))
                {
                    found.ReportDiagnostic(Diagnostic.Create(ActorDiagnostics.Lagging, call.Syntax.GetLocation(), protocol.Name, events.Name));
                }
            },
            OperationKind.Invocation);
    }

    private static bool IsHarmlessIn(ISymbol method) =>
        method.GetAttributes().Any(attribute => ActorTypes.IsNamed(attribute.AttributeClass, "MayLagAttribute"))
        || (method is IMethodSymbol { Name: "Handle", Parameters.Length: > 0 } handler && ActorTypes.IsQuestion(handler.Parameters[0].Type));

    // In work whose result is the reply to a request.
    private static bool IsForAsker(IOperation operation)
    {
        for (var each = operation; each is not null; each = each.Parent)
        {
            if (each is IArgumentOperation { Parent: IInvocationOperation call } && ActorTypes.IsRun(call.TargetMethod))
            {
                return ActorTypes.Is(call.TargetMethod.Parameters[0].Type, "IReplyTo");
            }
        }

        return false;
    }
}
