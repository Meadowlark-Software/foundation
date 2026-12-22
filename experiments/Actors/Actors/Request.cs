using System.Runtime.CompilerServices;

namespace Meadowlark.Foundation.Actors;

/// <summary>Looks into a protocol's message for the request it holds.</summary>
/// <remarks>Static: pure functions of the message.</remarks>
internal static class Request
{
    public static object? CaseOf<TMessage>(TMessage message) => message is IUnion union ? union.Value : message;

    /// <summary>Tells an actor a request that was asked of another, which then answers the asker.</summary>
    public static TellOutcome Forward<TMessage, TReply>(TMessage request, IReplyTo<TReply> replyTo, Func<TMessage, object?, TellOutcome> tell)
    {
        Expect<TMessage, TReply>(request);
        return replyTo is ReplyChannel<TReply> channel ? channel.PassOn(copy => tell(request, copy)) : tell(request, replyTo);
    }

    public static void Expect<TMessage, TReply>(TMessage message)
    {
        if (CaseOf(message) is var value and not IRequest<TReply>)
        {
            throw new ArgumentException($"Expected a request with a {typeof(TReply)} for its reply, but was given {value ?? "a default union"}.", nameof(message));
        }
    }
}
