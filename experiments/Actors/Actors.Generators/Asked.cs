using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Judges what a call to another actor may do to it.</summary>
/// <remarks>Static: pure functions of an operation.</remarks>
internal static class Asked
{
    /// <summary>Tells whether a call has another actor handle something other than a question.</summary>
    public static bool MayChangeAnother(IInvocationOperation call)
    {
        var method = call.TargetMethod.ReducedFrom ?? call.TargetMethod;
        return IsRequest(call) || (IsTell(method) && !(IsForward(method) && ActorTypes.IsQuestion(MessageOf(call, method, ProtocolOf(method)))));
    }

    /// <summary>Tells whether a call asks something that is not a question, or not known to be one.</summary>
    public static bool IsRequest(IInvocationOperation call)
    {
        var method = call.TargetMethod.ReducedFrom ?? call.TargetMethod;
        return ResultOf(method) is { } result && ActorTypes.Is(result, "AskOutcome") && ProtocolOf(method) is { } protocol
            && !ActorTypes.IsQuestion(MessageOf(call, method, protocol));
    }

    /// <returns>The type of the message, as written, if a call sends one that is saved first, by <c>ISendTo.Send</c> or a generated method.</returns>
    public static ITypeSymbol? SentWithSend(IInvocationOperation call)
    {
        var method = call.TargetMethod.ReducedFrom ?? call.TargetMethod;
        return IsSend(method) ? MessageOf(call, method, ProtocolOf(method)) : null;
    }

    /// <summary>Finds the protocol of the actor that a call has answer this one, by an ask or by a request that is saved and sent.</summary>
    public static ITypeSymbol? AskedForAnswer(IInvocationOperation call)
    {
        var method = call.TargetMethod.ReducedFrom ?? call.TargetMethod;
        if (SentWithSend(call) is { } message)
        {
            return ActorTypes.RepliesOf(message).Count > 0 ? ProtocolOf(method) : null;
        }

        return ResultOf(method) is { } result && ActorTypes.Is(result, "AskOutcome") ? ProtocolOf(method) : null;
    }

    private static bool IsSend(IMethodSymbol method) => ActorTypes.Is(method.IsExtensionMethod ? method.Parameters[0].Type : method.ContainingType, "ISendTo");

    /// <summary>Tells whether a call waits for another actor to take or handle a message, which is not saved to be sent.</summary>
    public static bool IsUnsavedDelivery(IInvocationOperation call)
    {
        var method = call.TargetMethod.ReducedFrom ?? call.TargetMethod;
        return method.ReturnType is INamedTypeSymbol { Name: "ValueTask" } && ProtocolOf(method) is { } protocol
            && (ActorTypes.IsNamed(ResultOf(method), "TellOutcome") || ActorTypes.IsNamed(ResultOf(method), "DeliveryOutcome"))
            && !ActorTypes.IsQuestion(MessageOf(call, method, protocol));
    }

    private static bool IsTell(IMethodSymbol method) =>
        IsSend(method)
        || (ProtocolOf(method) is not null
            && (ActorTypes.IsNamed(ResultOf(method), "TellOutcome") || ActorTypes.IsNamed(ResultOf(method), "DeliveryOutcome")));

    private static bool IsForward(IMethodSymbol method) => method.Parameters.Any(parameter => ActorTypes.Is(parameter.Type, "IReplyTo"));

    private static ITypeSymbol? ResultOf(IMethodSymbol method) =>
        method.ReturnType is INamedTypeSymbol { Name: "ValueTask", TypeArguments: { Length: 1 } results } ? results[0] : method.ReturnType;

    /// <returns>The protocol of the address a method is of, or extends.</returns>
    private static ITypeSymbol? ProtocolOf(IMethodSymbol method)
    {
        ITypeSymbol? address = method.IsExtensionMethod ? method.Parameters[0].Type : method.ContainingType;
        return address is INamedTypeSymbol named && (ActorTypes.IsAddress(named) || ActorTypes.Is(named, "ISendTo")) ? named.TypeArguments[0] : null;
    }

    private static ITypeSymbol? MessageOf(IInvocationOperation call, IMethodSymbol method, ITypeSymbol? protocol)
    {
        if (method.IsExtensionMethod)
        {
            // A generated method is named for its case.
            return protocol is INamedTypeSymbol { IsUnion: true } union
                ? union.UnionCaseTypes.FirstOrDefault(each => each.Name == method.Name || each.Name + "Async" == method.Name || "Forward" + each.Name == method.Name)
                : null;
        }

        return TypeOf(call.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal == 0));
    }

    private static ITypeSymbol? TypeOf(IArgumentOperation? argument)
    {
        // A message is written as its case, and converted to the protocol.
        var message = argument?.Value;
        while (message is IConversionOperation conversion)
        {
            message = conversion.Operand;
        }

        return message?.Type;
    }
}
