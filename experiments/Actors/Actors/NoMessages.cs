namespace Meadowlark.Foundation.Actors;

/// <summary>The protocol of an actor that takes no messages, of which there are none.</summary>
public sealed class NoMessages : IWireValue<NoMessages>
{
    private NoMessages()
    {
    }

    /// <summary>Makes the kind of a reaction that takes no messages. The generator calls it.</summary>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="name">The kind's name.</param>
    /// <param name="key">How its keys are written.</param>
    /// <returns>The kind.</returns>
    public static ActorKind<NoMessages, TKey> KindOf<TKey>(string name, ActorKey<TKey> key) => new(name, key, new NoMessages(), new WireReplies());

    void IWireValue<NoMessages>.Write(WireWriter writer, NoMessages value) => throw new NotSupportedException("There are no messages to write.");

    NoMessages IWireValue<NoMessages>.Read(WireReader reader) => throw new FormatException("This kind takes no messages, only the events of its stream.");
}
