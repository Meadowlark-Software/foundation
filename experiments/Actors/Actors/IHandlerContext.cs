namespace Meadowlark.Foundation.Actors;

/// <summary>What any actor may use while it handles a message.</summary>
public interface IHandlerContext
{
    /// <summary>Gets the clock the actor system or node was given.</summary>
    TimeProvider Time { get; }

    /// <summary>Gets a token cancelled when the actor starts to stop.</summary>
    CancellationToken Stopping { get; }

    /// <summary>
    /// Gets which message is being handled, the same however often it is handled again, or <see langword="null"/> for one that
    /// was only told or asked, a reply or a signal. Give it to an outside service, so that the service can tell a repeat.
    /// </summary>
    CommandId? Command { get; }

    /// <summary>Gets where the reply to the request being handled goes. The generated Receive uses it; a handler takes it as a parameter.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="request">The request being handled.</param>
    /// <returns>The reply channel, which drops the reply when nobody waits for one.</returns>
    IReplyTo<TReply> ReplyTo<TReply>(IRequest<TReply> request);
}
