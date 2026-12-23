namespace Meadowlark.Foundation.Actors;

/// <summary>Represents the events that a projection's or reaction's kind is given.</summary>
internal sealed class EventFeed<TActor, TMessage, TKey, TEvent, TAbout> : IEventFeed
    where TActor : IEventReader<TEvent, TAbout, TKey, TMessage>
{
    private readonly ActorKind<TMessage, TKey> _kind;
    private readonly EventStream<TEvent, TAbout> _stream;
    private readonly Func<TKey, IKeyedRef<TMessage>> _find;

    public EventFeed(ActorKind<TMessage, TKey> kind, EventStream<TEvent, TAbout> stream, Func<TKey, IKeyedRef<TMessage>> find)
    {
        _kind = kind;
        _stream = stream;
        _find = find;
    }

    public string Kind => _kind.Name;

    public string Stream => _stream.Name;

    public bool ReadsFromTheFirst => TActor.ReadsFromTheFirst;

    public IReadOnlyList<(string Key, Func<CommandId, CancellationToken, ValueTask<DeliveryOutcome>> Give)> Read(LoggedEvent logged)
    {
        var given = _stream.Decode(logged.Json) switch
        {
            DecodeOutcome<TEvent>.Decoded decoded => decoded.Message,
            DecodeOutcome<TEvent>.Malformed malformed => throw new FormatException(malformed.Reason),
        };
        var about = new GivenEvent(logged.Key, logged.PublishedAt);
        var info = _stream.InfoOf(about);
        var message = TActor.MessageOf(given);
        return [.. TActor.KeysOf(given, info).Select(key => (Name: _kind.EncodeKey(key), Key: key)).DistinctBy(each => each.Name).Select(each => (each.Name, Giving(each.Key)))];

        Func<CommandId, CancellationToken, ValueTask<DeliveryOutcome>> Giving(TKey key) =>
            (command, cancellationToken) => _find(key).DeliverAsync(message, null, command, about, cancellationToken);
    }
}
