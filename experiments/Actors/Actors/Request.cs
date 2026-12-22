using System.Runtime.CompilerServices;

namespace Meadowlark.Foundation.Actors;

/// <summary>Looks into a protocol's message for the request it holds.</summary>
/// <remarks>Static: pure functions of the message.</remarks>
internal static class Request
{
    public static object? CaseOf<TMessage>(TMessage message) => message is IUnion union ? union.Value : message;

    public static void Expect<TMessage, TReply>(TMessage message)
    {
        if (CaseOf(message) is var value and not IRequest<TReply>)
        {
            throw new ArgumentException($"Expected a request with a {typeof(TReply)} for its reply, but was given {value ?? "a default union"}.", nameof(message));
        }
    }
}
