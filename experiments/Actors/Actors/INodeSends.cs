namespace Meadowlark.Foundation.Actors;

/// <summary>Delivers the messages a node's actors have saved to send.</summary>
internal interface INodeSends
{
    /// <summary>Starts delivering messages, other than those already being delivered.</summary>
    /// <param name="sender">The actor that sent them.</param>
    /// <param name="source">What the sender's messages are numbered under.</param>
    /// <param name="messages">Every message the sender has saved, in order.</param>
    void Add(ActorPath sender, string source, IEnumerable<UnsentMessage> messages);

    /// <summary>Has an actor that another node owns now read its state again there, as what this node saved for it to do is not done here.</summary>
    void HandOverIfMoved(ActorPath actor);

    /// <summary>Starts an actor again if it has unsent messages, once the store can say, as it stopped not knowing.</summary>
    void Recover(ActorPath actor);
}
