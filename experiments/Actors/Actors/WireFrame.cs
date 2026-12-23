using System.Buffers;
using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>The JSON nodes exchange: a message, a reply, a ping, and the answer to each.</summary>
/// <remarks>Static: pure functions of what they write.</remarks>
internal static class WireFrame
{
    public const string Kind = "kind";
    public const string Key = "key";
    public const string Confirm = "confirm";
    public const string Wait = "waitMs";
    public const string Source = "source";
    public const string Trace = "trace";
    public const string SentAt = "sentAt";
    public const string About = "about";
    public const string PublishedAt = "publishedAt";
    public const string Number = "number";
    public const string WantsReply = "wantsReply";
    public const string RepliesTo = "repliesTo";
    public const string Failures = "failures";
    public const string ReplyTo = "replyTo";
    public const string Message = "message";
    public const string Reply = "reply";
    public const string Value = "value";
    public const string Ping = "ping";
    public const string NodesChanged = "nodesChanged";
    public const string Finished = "finished";
    public const string Answer = "answer";
    public const string SetAside = "setAside";
    public const string ReadAgain = "readAgain";
    public const string Retry = "retry";
    public const string Known = "known";
    public const string Hold = "holdMs";

    private const string Reason = "reason";
    private const string Later = "later";

    public static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };

    public static byte[] Write(Action<Utf8JsonWriter> properties)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            properties(json);
            json.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>Writes one value, which need not be an object.</summary>
    public static byte[] WriteValue(Action<Utf8JsonWriter> value)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            value(json);
        }

        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>Writes a message to an actor.</summary>
    public static byte[] WriteMessage((string Kind, string Key) actor, Sending sending, Action<Utf8JsonWriter> message) => Write(json =>
    {
        json.WriteString(Kind, actor.Kind);
        json.WriteString(Key, actor.Key);
        json.WriteString(Confirm, sending.Confirm.ToString());
        json.WriteNumber(Wait, (long)sending.Wait.TotalMilliseconds);
        if (sending.Command is { } command)
        {
            json.WriteString(Source, command.Source);
            json.WriteNumber(Number, command.Number);
            json.WriteNumber(Failures, sending.Failures);
            json.WriteBoolean(WantsReply, sending.WantsReply);
        }

        if (sending.SentAt is { } sentAt)
        {
            json.WriteNumber(SentAt, sentAt.ToUnixTimeMilliseconds());
        }

        if (sending.Event is { } given)
        {
            json.WriteString(About, given.About);
            json.WriteNumber(PublishedAt, given.PublishedAt.ToUnixTimeMilliseconds());
        }

        if (sending.RepliesTo is { } request)
        {
            WriteCommand(json, RepliesTo, request);
        }

        if (sending.ReplyTo is not null)
        {
            json.WriteString(ReplyTo, sending.ReplyTo);
        }

        if (sending.Known is { } known)
        {
            json.WriteString(Known, known.Hash);
            json.WriteNumber(Hold, (long)known.Hold.TotalMilliseconds);
        }

        if (sending.Trace is not null)
        {
            json.WriteString(Trace, sending.Trace);
        }

        json.WritePropertyName(Message);
        message(json);
    });

    /// <summary>Writes the reply to an ask, given where that waits, as node/id.</summary>
    public static byte[] WriteReply(string address, byte[] reply) => Write(json =>
    {
        json.WriteString(Reply, address[(address.IndexOf('/', StringComparison.Ordinal) + 1)..]);
        json.WritePropertyName(Value);
        json.WriteRawValue(reply);
    });

    /// <summary>Writes that a command an actor handled will not be given to it again, by a sender that waits so long for each answer.</summary>
    public static byte[] WriteFinished((string Kind, string Key) actor, CommandId command, TimeSpan wait) => Write(json =>
    {
        json.WriteString(Kind, actor.Kind);
        json.WriteString(Key, actor.Key);
        json.WriteStartObject(Finished);
        json.WriteString(Source, command.Source);
        json.WriteNumber(Number, command.Number);
        json.WriteNumber(Wait, (long)wait.TotalMilliseconds);
        json.WriteEndObject();
    });

    /// <summary>Writes that an actor is to try a message it set aside again, or drop it.</summary>
    public static byte[] WriteSetAside((string Kind, string Key) actor, CommandId command, bool isRetry) => Write(json =>
    {
        json.WriteString(Kind, actor.Kind);
        json.WriteString(Key, actor.Key);
        json.WriteStartObject(SetAside);
        json.WriteString(Source, command.Source);
        json.WriteNumber(Number, command.Number);
        json.WriteBoolean(Retry, isRetry);
        json.WriteEndObject();
    });

    public static byte[] WriteReadAgain((string Kind, string Key) actor) => Write(json =>
    {
        json.WriteString(Kind, actor.Kind);
        json.WriteString(Key, actor.Key);
        json.WriteBoolean(ReadAgain, true);
    });

    public static void WriteCommand(Utf8JsonWriter json, string property, CommandId command)
    {
        json.WriteStartObject(property);
        json.WriteString(Source, command.Source);
        json.WriteNumber(Number, command.Number);
        json.WriteEndObject();
    }

    public static CommandId ReadCommand(JsonElement json) =>
        new(new WireReader(json).Field(Source, WireValues.OfString), json.GetProperty(Number).GetUInt64());

    /// <returns>When an event was published, or <see langword="null"/> if that is not said.</returns>
    public static DateTimeOffset? ReadPublishedAt(JsonElement json) =>
        json.TryGetProperty(PublishedAt, out var at) ? DateTimeOffset.FromUnixTimeMilliseconds(at.GetInt64()) : null;

    public static byte[] WriteAnswer(WireAnswer answer, string? reason = null) => Write(json =>
    {
        json.WriteString(Answer, answer.ToString());
        if (reason is not null)
        {
            json.WriteString(Reason, reason);
        }
    });

    /// <summary>Writes that a message was handled, with what its sender wants to know.</summary>
    public static byte[] WriteHandled(SentAnswer answer) => Write(json =>
    {
        json.WriteString(Answer, nameof(WireAnswer.Handled));
        if (answer.Reply is not null)
        {
            json.WritePropertyName(Reply);
            json.WriteRawValue(answer.Reply);
        }
        else if (answer.IsLater)
        {
            json.WriteBoolean(Later, true);
        }
    });

    /// <returns>What came with the answer that a message was handled.</returns>
    public static SentAnswer ReadHandled(byte[] answer)
    {
        using var document = JsonDocument.Parse(answer, Strict);
        var reply = document.RootElement.TryGetProperty(Reply, out var given) ? System.Text.Encoding.UTF8.GetBytes(given.GetRawText()) : null;
        return new SentAnswer(reply, document.RootElement.TryGetProperty(Later, out _));
    }

    public static (WireAnswer Answer, string Reason) ReadAnswer(byte[] bytes)
    {
        using var document = JsonDocument.Parse(bytes, Strict);
        return (WireValues.Enum<WireAnswer>().Read(new WireReader(document.RootElement.GetProperty(Answer))),
            document.RootElement.TryGetProperty(Reason, out var reason) ? reason.GetString() ?? string.Empty : string.Empty);
    }

    /// <summary>Writes what became of a message that is not simply its name.</summary>
    public static byte[] WriteAnswer(TellOutcome outcome) => outcome switch
    {
        TellOutcome.Accepted => WriteAnswer(WireAnswer.Accepted),
        TellOutcome.MailboxFull => WriteAnswer(WireAnswer.MailboxFull),
        TellOutcome.Stopped => WriteAnswer(WireAnswer.Stopped),
        TellOutcome.Refused refused => WriteAnswer(WireAnswer.Refused, refused.Reason),
        TellOutcome.Unreachable unreachable => WriteAnswer(WireAnswer.Refused, $"The node could not reach '{unreachable.Node}'."),
    };
}
