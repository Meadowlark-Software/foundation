using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>The messages one actor has sent and its receivers have not yet handled, saved with its state.</summary>
internal sealed class Outbox
{
    private const string Sends = "sends";
    private const string Source = "source";
    private const string Last = "last";
    private const string Unsent = "unsent";
    private const string Awaited = "awaited";

    private readonly List<UnsentMessage> _unsent = [];

    // Requests that are handled, but whose replies are to come later.
    private readonly List<UnsentMessage> _awaited = [];

    // Null until the first send. Unique, so numbers that start again after a state is deleted do not pass for old ones.
    private string? _source;
    private ulong _last;

    /// <summary>Gets a value indicating whether any message is still to be sent.</summary>
    public bool HasMessages => _unsent.Count > 0;

    /// <summary>Gets a value indicating whether nothing is to be sent, nor a reply to come.</summary>
    public bool IsEmpty => _unsent.Count == 0 && _awaited.Count == 0;

    /// <summary>Tells whether a saved actor has messages to send, without knowing its state.</summary>
    public static bool HasUnsent(byte[] json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, WireFrame.Strict);
            return document.RootElement.TryGetProperty(Sends, out var sends) && sends.GetProperty(Unsent).GetArrayLength() > 0;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            // Unreadable, which starting the actor would say, so the first message to it does.
            return false;
        }
    }

    /// <summary>Finds the events that a saved actor has yet to publish to a stream, by the numbers of its own that they have.</summary>
    public static IReadOnlyList<CommandId> UnpublishedIn(byte[] json, string stream)
    {
        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        var outbox = new Outbox();
        outbox.Read(document.RootElement);
        return [.. outbox._unsent.Where(message => message.Stream == stream).Select(message => new CommandId(outbox._source!, message.Number))]; // Not null once anything was sent.
    }

    /// <summary>Lists the requests in a saved actor whose replies it has yet to handle.</summary>
    public static IEnumerable<CommandId> AwaitingReplies(JsonElement saved)
    {
        var outbox = new Outbox();
        outbox.Read(saved);
        return outbox._unsent.Concat(outbox._awaited).Where(message => message.WantsReply).Select(message => new CommandId(outbox._source!, message.Number)); // Not null once anything was sent.
    }

    /// <param name="sender">The actor.</param>
    /// <param name="receiver">Whom it sends to.</param>
    /// <param name="message">The message.</param>
    /// <param name="wantsReply">Tells of a kind, and the name of a request, whether its reply is wanted.</param>
    /// <param name="time">The clock.</param>
    public void Add<TMessage>(ActorPath sender, IActorRef<TMessage> receiver, TMessage message, Func<string, string, bool> wantsReply, TimeProvider time)
    {
        if (receiver is not IKeyedRef<TMessage> { Kind: var kind })
        {
            throw new ArgumentException($"'{receiver.Path}' was not found by kind and key from a node, so it cannot be sent to later.", nameof(receiver));
        }

        Begin(sender, time);
        _unsent.Add(new UnsentMessage(
            Number: ++_last,
            Kind: kind.Name,
            Key: receiver.Path.Name,
            Json: kind.Encode(message),
            WantsReply: Request.CaseOf(message) is { } request && wantsReply(kind.Name, request.GetType().Name)));
    }

    /// <summary>Adds a reply or an event, which is numbered as the messages are.</summary>
    public void Add(ActorPath sender, UnsentMessage other, TimeProvider time)
    {
        Begin(sender, time);
        _unsent.Add(other with { Number = ++_last });
    }

    /// <summary>Numbers what is sent from now on as another source would, once all sent before is handled.</summary>
    public void StartOver()
    {
        _source = null;
        _last = 0;
    }

    /// <returns>The message, or <see langword="null"/> once it is removed.</returns>
    public UnsentMessage? Find(CommandId command) =>
        command.Source == _source ? _unsent.Concat(_awaited).FirstOrDefault(message => message.Number == command.Number) : null;

    /// <summary>Sends a request no more, but keeps it for the reply that comes later.</summary>
    public void Await(UnsentMessage message)
    {
        if (_unsent.Remove(message))
        {
            _awaited.Add(message);
        }
    }

    public void Remove(string source, ulong number)
    {
        if (source == _source)
        {
            _unsent.RemoveAll(message => message.Number == number);
            _awaited.RemoveAll(message => message.Number == number);
        }
    }

    /// <summary>Gets what is to be sent as it is now, and what it is numbered under.</summary>
    public (string? Source, IReadOnlyList<UnsentMessage> Messages) Take() => (_source, [.. _unsent]);

    public void Write(Utf8JsonWriter json)
    {
        if (_source is null)
        {
            return;
        }

        json.WriteStartObject(Sends);
        json.WriteString(Source, _source);
        json.WriteNumber(Last, _last);
        WriteAll(json, Unsent, _unsent);
        if (_awaited.Count > 0)
        {
            WriteAll(json, Awaited, _awaited);
        }

        json.WriteEndObject();
    }

    public void Read(JsonElement saved)
    {
        _unsent.Clear();
        _awaited.Clear();
        _source = null;
        _last = 0;
        if (!saved.TryGetProperty(Sends, out var sends))
        {
            return;
        }

        var reader = new WireReader(sends);
        _source = reader.Field(Source, WireValues.OfString);
        _last = sends.GetProperty(Last).GetUInt64();
        _unsent.AddRange(ReadAll(sends.GetProperty(Unsent)));
        if (sends.TryGetProperty(Awaited, out var awaited))
        {
            _awaited.AddRange(ReadAll(awaited));
        }
    }

    private static void WriteAll(Utf8JsonWriter json, string name, List<UnsentMessage> messages)
    {
        json.WriteStartArray(name);
        foreach (var message in messages)
        {
            json.WriteStartObject();
            json.WriteNumber(WireFrame.Number, message.Number);
            json.WriteString(WireFrame.Kind, message.Kind);
            json.WriteString(WireFrame.Key, message.Key);
            json.WritePropertyName(WireFrame.Message);
            json.WriteRawValue(message.Json);
            if (message.WantsReply)
            {
                json.WriteBoolean(WireFrame.WantsReply, true);
            }

            if (message.RepliesTo is { } request)
            {
                WireFrame.WriteCommand(json, WireFrame.RepliesTo, request);
            }

            if (message.PublishedAt is { } publishedAt)
            {
                json.WriteNumber(WireFrame.PublishedAt, publishedAt.ToUnixTimeMilliseconds());
            }

            if (message.Trace is not null)
            {
                json.WriteString(WireFrame.Trace, message.Trace);
            }

            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    private static IEnumerable<UnsentMessage> ReadAll(JsonElement messages)
    {
        foreach (var each in messages.EnumerateArray())
        {
            var message = new WireReader(each);
            yield return new UnsentMessage(
                Number: each.GetProperty(WireFrame.Number).GetUInt64(),
                Kind: message.Field(WireFrame.Kind, WireValues.OfString),
                Key: message.Field(WireFrame.Key, WireValues.OfString),
                Json: System.Text.Encoding.UTF8.GetBytes(each.GetProperty(WireFrame.Message).GetRawText()),
                WantsReply: each.TryGetProperty(WireFrame.WantsReply, out _))
            {
                PublishedAt = WireFrame.ReadPublishedAt(each),
                Trace = each.TryGetProperty(WireFrame.Trace, out var trace) ? trace.GetString() : null,
                RepliesTo = each.TryGetProperty(WireFrame.RepliesTo, out var request) ? WireFrame.ReadCommand(request) : null,
            };
        }
    }

    private void Begin(ActorPath sender, TimeProvider time) => _source ??= $"{sender}@{Guid.CreateVersion7(time.GetUtcNow()):N}";
}
