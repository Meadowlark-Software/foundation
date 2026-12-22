namespace Meadowlark.Foundation.Actors;

/// <summary>An actor that handles the replies to requests it sent with <c>Send</c>.</summary>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
/// <remarks>
/// The generator implements it for a class with <c>HandleReply</c> methods, each of which takes a request and its reply, and
/// if it likes the key of the actor that replied and the context.
/// </remarks>
public interface IReplyHandler<TMessage>
{
    /// <summary>Tells whether the reply to a request is wanted.</summary>
    /// <param name="kind">The kind it is sent to.</param>
    /// <param name="request">The name of its case.</param>
    /// <returns>Whether there is a method for it.</returns>
    bool HandlesReplyTo(string kind, string request);

    /// <summary>Handles a reply.</summary>
    /// <param name="reply">The reply, and the request it is to.</param>
    /// <param name="context">The actor's own context.</param>
    /// <returns>A task that completes when it is handled.</returns>
    ValueTask ReceiveReply(SentReply reply, IActorContext<TMessage> context);
}
