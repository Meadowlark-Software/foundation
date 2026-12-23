namespace Meadowlark.Foundation.Actors;

/// <summary>Where a saved actor sends another the messages that must arrive, which is all it can be used for.</summary>
/// <typeparam name="TMessage">The other actor's protocol.</typeparam>
/// <remarks>
/// A message is saved with the sender's state, and then sent until it is handled. If the handler that sends it then fails, nothing
/// is sent. Messages to one actor arrive in order. One that keeps its state handles each once; another may be given one twice.
/// <para>
/// If the message is a request, its reply comes to the sender's <c>HandleReply</c> for it, a method that takes the request and the
/// reply, and if it likes the other's key and the context. A reply is handled once, however often either process ends in between. The receiver
/// must give it before its handler returns, or keep who sent the request, as an <see cref="Asker{TReply}"/>, in the state.
/// </para>
/// </remarks>
public interface ISendTo<TMessage>
{
    /// <summary>Sends a message that must arrive. The generator writes a shorter method for each message.</summary>
    /// <param name="message">The message.</param>
    /// <exception cref="InvalidOperationException">The sender is not handling a message, so there is no save for this to go with.</exception>
    void Send(TMessage message);
}
