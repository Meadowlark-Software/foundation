using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>The messages one actor has sent and its receivers have not yet handled, saved with its state.</summary>
internal sealed class Outbox
{
    private const string Sends = "sends";
    private const string Source = "source";
    private const string Last = "last";
    private const string Unsent = "unsent";

    private readonly List<UnsentMessage> _unsent = [];

    // Null until the first send. Unique, so numbers that start again after a state is deleted do not pass for old ones.
    private string? _source;
    private ulong _last;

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

    /// <summary>Lists the requests in a saved actor whose replies it has yet to handle.</summary>
    public static IEnumerable<CommandId> AwaitingReplies(JsonElement saved)
    {
        var outbox = new Outbox();
        outbox.Read(saved);
        return outbox._unsent.Where(message => message.WantsReply).Select(message => new CommandId(outbox._source!, message.Number)); // Not null once anything was sent.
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

        _source ??= $"{sender}@{Guid.CreateVersion7(time.GetUtcNow()):N}";
        _unsent.Add(new UnsentMessage(
            Number: ++_last,
            Kind: kind.Name,
            Key: receiver.Path.Name,
            Json: kind.Encode(message),
            WantsReply: Request.CaseOf(message) is { } request && wantsReply(kind.Name, request.GetType().Name)));
    }

    /// <returns>The message, or <see langword="null"/> once it is removed.</returns>
    public UnsentMessage? Find(CommandId command) =>
        command.Source == _source ? _unsent.Find(message => message.Number == command.Number) : null;

    public void Remove(string source, ulong number)
    {
        if (source == _source)
        {
            _unsent.RemoveAll(message => message.Number == number);
        }
    }

    public void Dispatch(ActorPath sender, INodeSends? sends)
    {
        if (_source is not null && _unsent.Count > 0)
        {
            sends?.Add(sender, _source, _unsent);
        }
    }

    public void Write(Utf8JsonWriter json)
    {
        if (_source is null)
        {
            return;
        }

        json.WriteStartObject(Sends);
        json.WriteString(Source, _source);
        json.WriteNumber(Last, _last);
        json.WriteStartArray(Unsent);
        foreach (var message in _unsent)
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

            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    public void Read(JsonElement saved)
    {
        _unsent.Clear();
        _source = null;
        _last = 0;
        if (!saved.TryGetProperty(Sends, out var sends))
        {
            return;
        }

        var reader = new WireReader(sends);
        _source = reader.Field(Source, WireValues.OfString);
        _last = sends.GetProperty(Last).GetUInt64();
        foreach (var each in sends.GetProperty(Unsent).EnumerateArray())
        {
            var message = new WireReader(each);
            _unsent.Add(new UnsentMessage(
                Number: each.GetProperty(WireFrame.Number).GetUInt64(),
                Kind: message.Field(WireFrame.Kind, WireValues.OfString),
                Key: message.Field(WireFrame.Key, WireValues.OfString),
                Json: System.Text.Encoding.UTF8.GetBytes(each.GetProperty(WireFrame.Message).GetRawText()),
                WantsReply: each.TryGetProperty(WireFrame.WantsReply, out _)));
        }
    }
}
