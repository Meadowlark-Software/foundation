using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reports a projection that uses what may be otherwise when it is worked out again, such as the time.</summary>
/// <remarks>
/// It looks at what an event goes through: <c>KeysOf</c>, the handler, how the actor is made, and its own methods those call. It
/// does not see into another class. The test kit works each projection out again, which finds some of what is left.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ProjectionAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.BadReader];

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
        if (actor.AllInterfaces.FirstOrDefault(ActorTypes.IsProjection) is not { } projection)
        {
            return;
        }

        var methods = new OwnMethods<(Location At, string What)>();
        context.RegisterOperationAction(
            found =>
            {
                if (OutsideWorld.UsedBy(found.Operation) is { } what)
                {
                    methods.Does(found.ContainingSymbol, (found.Operation.Syntax.GetLocation(), what));
                }

                if (CalledBy(found.Operation) is { } called && SymbolEqualityComparer.Default.Equals(called.ContainingType, actor))
                {
                    methods.Calls(found.ContainingSymbol, called);
                }
            },
            OperationKind.Invocation,
            OperationKind.PropertyReference,
            OperationKind.FieldReference,
            OperationKind.ObjectCreation,
            OperationKind.MethodReference);
        context.RegisterSymbolEndAction(end =>
        {
            var given = projection.TypeArguments[0];
            var used = actor.GetMembers().Where(member => IsForEvents(member, given)).SelectMany(methods.DoneBy);
            foreach (var (at, what) in used.GroupBy(each => each.At).Select(same => same.First()))
            {
                end.ReportDiagnostic(Diagnostic.Create(
                    ActorDiagnostics.BadReader,
                    at,
                    $"{actor.Name} is a projection, which must come out the same whenever it is worked out again, but uses {what}; have the publisher put the value in the event, take an EventInfo<TKey> for when it was published, or do this in an IReaction"));
            }
        });
    }

    // What sets a field or property is done as the actor is made.
    private static bool IsForEvents(ISymbol member, ITypeSymbol given) => member switch
    {
        IFieldSymbol or IPropertySymbol => true,
        IMethodSymbol { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor } => true,
        IMethodSymbol { Name: "KeysOf" } => true,
        IMethodSymbol { Name: "Handle", Parameters.Length: > 0 } handler => SymbolEqualityComparer.Default.Equals(handler.Parameters[0].Type, given),
        _ => false,
    };

    private static ISymbol? CalledBy(IOperation operation) => operation switch
    {
        IInvocationOperation call => call.TargetMethod,
        IMethodReferenceOperation reference => reference.Method,
        IPropertyReferenceOperation reference => reference.Property.GetMethod,
        _ => null,
    };
}
