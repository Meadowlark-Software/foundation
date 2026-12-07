namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>
/// The settings one context's outbox was added with, and the event types it carries with the names they are stored
/// under.
/// </summary>
/// <remarks>Filled while services are registered, and only read after.</remarks>
internal sealed class OutboxEvents<TContext>
{
    private readonly Dictionary<Type, string> _names = [];
    private readonly Dictionary<string, Type> _types = new(StringComparer.Ordinal);

    public OutboxEvents(OutboxSettings settings)
    {
        Settings = settings;
    }

    public OutboxSettings Settings { get; }

    public void Add(Type eventType, string name)
    {
        if (_names.TryGetValue(eventType, out var existing))
        {
            throw new InvalidOperationException($"{eventType.Name} is already an event of {typeof(TContext).Name}'s outbox, named {existing}.");
        }

        if (_types.TryGetValue(name, out var other))
        {
            throw new InvalidOperationException($"{other.Name} already has the name {name} in {typeof(TContext).Name}'s outbox; give {eventType.Name} another.");
        }

        _names[eventType] = name;
        _types[name] = eventType;
    }

    public string NameOf(Type eventType) =>
        _names.TryGetValue(eventType, out var name)
            ? name
            : throw new InvalidOperationException(
                $"{eventType.Name} is not an event of {typeof(TContext).Name}'s outbox; add it with AddOutboxEvent.");

    public Type? TypeNamed(string name) => _types.GetValueOrDefault(name);
}
