namespace Meadowlark.Foundation.Actors;

/// <summary>The channel a request carries for its one reply.</summary>
/// <typeparam name="TReply">The reply's type.</typeparam>
public interface IReplyTo<in TReply>
{
    /// <summary>Sends the reply. A second reply to the same request throws <see cref="InvalidOperationException"/>.</summary>
    /// <param name="reply">The reply.</param>
    void Reply(TReply reply);
}
