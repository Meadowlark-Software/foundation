using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reports a handler of an <c>IQuestion</c> that does more than read.</summary>
/// <remarks>
/// It sees what the actor's own methods set and send. It does not see a change inside an object the actor holds, such as an
/// item added to its list, nor what a service it calls does.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class QuestionAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [ActorDiagnostics.ChangingQuestion];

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
        var questions = actor.GetMembers("Handle").OfType<IMethodSymbol>()
            .Where(method => method.Parameters.Length > 0 && ActorTypes.IsQuestion(method.Parameters[0].Type))
            .ToList();
        if (!ActorTypes.IsActor(actor) || questions.Count == 0)
        {
            return;
        }

        var methods = new OwnMethods<(int At, string What)>();
        context.RegisterOperationAction(
            found =>
            {
                if (TargetOf(found.Operation) is { } target && OwnMemberIn(target) is { } member && !ActorTypes.IsNotSaved(member))
                {
                    methods.Does(found.ContainingSymbol, (found.Operation.Syntax.SpanStart, $"sets {member.Name}"));
                }
            },
            OperationKind.SimpleAssignment,
            OperationKind.CompoundAssignment,
            OperationKind.CoalesceAssignment,
            OperationKind.Increment,
            OperationKind.Decrement);
        context.RegisterOperationAction(
            found =>
            {
                var call = (IInvocationOperation)found.Operation;
                if (Asked.MayChangeAnother(call))
                {
                    methods.Does(found.ContainingSymbol, (call.Syntax.SpanStart, $"calls {call.TargetMethod.Name}"));
                }
                else if (SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, actor))
                {
                    methods.Calls(found.ContainingSymbol, call.TargetMethod);
                }
            },
            OperationKind.Invocation);
        context.RegisterSymbolEndAction(end =>
        {
            foreach (var question in questions)
            {
                if (methods.DoneBy(question).OrderBy(done => done.At).Select(done => done.What).FirstOrDefault() is { } what)
                {
                    end.ReportDiagnostic(Diagnostic.Create(
                        ActorDiagnostics.ChangingQuestion, question.Locations[0], question.Parameters[0].Type.Name, what));
                }
            }
        });
    }

    private static IOperation? TargetOf(IOperation operation) => operation switch
    {
        IAssignmentOperation assignment => assignment.Target,
        IIncrementOrDecrementOperation step => step.Target,
        _ => null,
    };

    /// <returns>The actor's field or property that is set, or that holds what is, such as an array.</returns>
    private static ISymbol? OwnMemberIn(IOperation? target) => target switch
    {
        IMemberReferenceOperation member when ActorTypes.IsThis(member.Instance) => member.Member,
        IMemberReferenceOperation member => OwnMemberIn(member.Instance),
        IArrayElementReferenceOperation element => OwnMemberIn(element.ArrayReference),
        _ => null,
    };
}
