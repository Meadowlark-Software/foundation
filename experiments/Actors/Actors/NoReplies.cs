namespace Meadowlark.Foundation.Actors;

/// <summary>For messages that no node sent, which have nowhere to send a reply.</summary>
internal sealed class NoReplies : IReplyDirectory
{
    public string Export<TReply>(IReplyTo<TReply> reply, IWireValue<TReply> wire) =>
        throw new NotSupportedException("A message that expects a reply can only be sent through an actor's address.");

    public IReplyTo<TReply> Import<TReply>(string address, IWireValue<TReply> wire) =>
        throw new FormatException("A message from outside the actors' nodes cannot expect a reply.");
}
