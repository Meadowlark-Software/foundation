namespace Meadowlark.Foundation.Actors;

/// <summary>Turns the reply channel of one request into an address another process can reply to, and back.</summary>
internal interface IWireReply
{
    /// <returns>The address, or <see langword="null"/> when nobody waits for the reply.</returns>
    string? Export(object replyTo, NodeReplies replies);

    object Import(string address, NodeReplies replies);

    /// <param name="replyTo">The channel to one who follows the actor.</param>
    /// <param name="known">The reply they have.</param>
    /// <param name="time">The actor's clock.</param>
    /// <returns>A channel that tells them only another.</returns>
    object Follow(object replyTo, KnownReply known, TimeProvider time);

    /// <returns>A channel whose reply is kept with a delivery.</returns>
    ISavedReplyTo KeepWith(Delivery delivery);
}
