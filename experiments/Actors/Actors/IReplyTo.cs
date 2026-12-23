namespace Meadowlark.Foundation.Actors;

/// <summary>Where the one reply to a request goes, for a handler that does not return it.</summary>
/// <typeparam name="TReply">The reply's type.</typeparam>
/// <remarks>
/// A handler that takes one can pass the request on with <see cref="IActorRef{TMessage}.Forward"/>, have work reply with the
/// context's <c>Run</c>, or keep it in a field and reply while handling a later message. An actor that keeps its state takes an
/// <see cref="Asker{TReply}"/> for that instead, which can be saved. One that does none of these leaves the asker to time out, so return the reply where you can. If the handler fails and has not passed the
/// request on, the asker is told so.
/// </remarks>
public interface IReplyTo<in TReply>
{
    /// <summary>Sends the reply. A second reply to the same request throws <see cref="InvalidOperationException"/>.</summary>
    /// <param name="reply">The reply.</param>
    void Reply(TReply reply);
}
