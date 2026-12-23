using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Tells what part of a class goes on beside an actor's handlers, and what runs in them.</summary>
/// <remarks>Static: pure functions of an operation.</remarks>
internal static class Beside
{
    /// <summary>How an operation runs beside the handlers.</summary>
    public enum Way
    {
        /// <summary>It does not, or only if what it is in does.</summary>
        None,

        /// <summary>In work given to <c>IActorContext.Run</c>.</summary>
        Run,

        /// <summary>In a task that nobody awaits.</summary>
        Unawaited,
    }

    /// <summary>Finds what an operation is in that others can call: a local function, a local that holds a lambda, or the member.</summary>
    public static ISymbol Enclosing(IOperation operation, ISymbol member)
    {
        for (var each = operation.Parent; each is not null; each = each.Parent)
        {
            if (OwnCaller(each) is { } own)
            {
                return own;
            }
        }

        return member;
    }

    /// <summary>Finds how an operation runs, as far as what encloses it says.</summary>
    public static Way Of(IOperation operation)
    {
        // What is given to a task is worked out before it starts, unless it is in a lambda.
        var isLater = operation is IInvocationOperation called && IsTask(called.Type);
        for (var each = operation.Parent; each is not null && OwnCaller(each) is null; each = each.Parent)
        {
            switch (each)
            {
                case IArgumentOperation { Parent: IInvocationOperation call } when ActorTypes.IsRun(call.TargetMethod):
                    return Way.Run;
                case IAnonymousFunctionOperation:
                    isLater = true;
                    break;
                case IExpressionStatementOperation { Operation.Type: { } type } when isLater && IsTask(type):
                case ISimpleAssignmentOperation { Target: IDiscardOperation, Value.Type: { } given } when isLater && IsTask(given):
                    return Way.Unawaited;
            }
        }

        return Way.None;
    }

    /// <summary>Finds which of a class's own methods, local functions and lambdas in locals an operation calls or passes on.</summary>
    public static ISymbol? CalledBy(IOperation operation, INamedTypeSymbol type)
    {
        var called = operation switch
        {
            IInvocationOperation call => call.TargetMethod,
            IMethodReferenceOperation reference => reference.Method,
            ILocalReferenceOperation { Local: { Type.TypeKind: TypeKind.Delegate } local } => (ISymbol)local,
            _ => null,
        };
        return called is ILocalSymbol || SymbolEqualityComparer.Default.Equals(called?.ContainingType, type) ? called : null;
    }

    private static ISymbol? OwnCaller(IOperation operation) => operation switch
    {
        ILocalFunctionOperation local => local.Symbol,
        IAnonymousFunctionOperation lambda => HolderOf(lambda),
        _ => null,
    };

    private static ISymbol? HolderOf(IAnonymousFunctionOperation lambda)
    {
        var holder = lambda.Parent;
        while (holder is IDelegateCreationOperation or IConversionOperation or IVariableInitializerOperation)
        {
            holder = holder.Parent;
        }

        return (holder as IVariableDeclaratorOperation)?.Symbol;
    }

    private static bool IsTask(ITypeSymbol? type) =>
        type?.Name is "Task" or "ValueTask" && type.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks";
}
