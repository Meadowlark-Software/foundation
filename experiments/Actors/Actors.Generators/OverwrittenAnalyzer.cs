using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>
/// Reports <c>State = State with { Free = Release() }</c> where <c>Release</c> sets the state too: the old one was read
/// first, so what <c>Release</c> did is overwritten.
/// </summary>
/// <remarks>It sees one assignment at a time, not an old state kept in a local.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OverwrittenAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.Overwritten];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolStartAction(Start, SymbolKind.NamedType);
    }

    private static void Start(SymbolStartAnalysisContext context)
    {
        if (!ActorTypes.IsStateful((INamedTypeSymbol)context.Symbol))
        {
            return;
        }

        var methods = new OwnMethods<bool>();
        var suspects = new ConcurrentBag<IInvocationOperation>();
        context.RegisterOperationAction(
            found =>
            {
                var assignment = (ISimpleAssignmentOperation)found.Operation;
                if (!IsState(assignment.Target))
                {
                    return;
                }

                methods.Does(found.ContainingSymbol, true);
                var parts = assignment.Value.DescendantsAndSelf().ToList();
                var reads = parts.Where(IsState).Select(read => read.Syntax.SpanStart).ToList();
                foreach (var call in parts.OfType<IInvocationOperation>().Where(IsOwn))
                {
                    // Parts run in the order they are written, but a call's arguments start after it does.
                    if (reads.Any(read => read < call.Syntax.SpanStart))
                    {
                        suspects.Add(call);
                    }
                }
            },
            OperationKind.SimpleAssignment);
        context.RegisterOperationAction(
            found =>
            {
                if (found.Operation is IInvocationOperation call && IsOwn(call))
                {
                    methods.Calls(found.ContainingSymbol, call.TargetMethod);
                }
            },
            OperationKind.Invocation);
        context.RegisterSymbolEndAction(end =>
        {
            foreach (var call in suspects.Where(call => methods.DoneBy(call.TargetMethod).Count > 0))
            {
                end.ReportDiagnostic(Diagnostic.Create(ActorDiagnostics.Overwritten, call.Syntax.GetLocation(), call.TargetMethod.Name));
            }
        });
    }

    private static bool IsOwn(IInvocationOperation call) => ActorTypes.IsThis(call.Instance);

    private static bool IsState(IOperation operation) =>
        operation is IPropertyReferenceOperation { Property.Name: "State" } property && ActorTypes.IsThis(property.Instance);
}
