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
    public const string Number = "number";
    public const string WantsReply = "wantsReply";
    public const string Failures = "failures";
    public const string ReplyTo = "replyTo";
    public const string Message = "message";
    public const string Reply = "reply";
    public const string Value = "value";
    public const string Ping = "ping";
    public const string Finished = "finished";
    public const string Answer = "answer";

    private const string Reason = "reason";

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

        if (sending.ReplyTo is not null)
        {
            json.WriteString(ReplyTo, sending.ReplyTo);
        }

        json.WritePropertyName(Message);
        message(json);
    });

    /// <summary>Writes that a command an actor handled will not be given to it again.</summary>
    public static byte[] WriteFinished((string Kind, string Key) actor, CommandId command) => Write(json =>
    {
        json.WriteString(Kind, actor.Kind);
        json.WriteString(Key, actor.Key);
        json.WriteStartObject(Finished);
        json.WriteString(Source, command.Source);
        json.WriteNumber(Number, command.Number);
        json.WriteEndObject();
    });

    public static CommandId ReadCommand(JsonElement json) =>
        new(new WireReader(json).Field(Source, WireValues.OfString), json.GetProperty(Number).GetUInt64());

    public static byte[] WriteAnswer(WireAnswer answer, string? reason = null) => Write(json =>
    {
        json.WriteString(Answer, answer.ToString());
        if (reason is not null)
        {
            json.WriteString(Reason, reason);
        }
    });

    /// <summary>Writes that a message was handled, with its reply if its sender wants one.</summary>
    public static byte[] WriteHandled(byte[]? reply) => Write(json =>
    {
        json.WriteString(Answer, nameof(WireAnswer.Handled));
        if (reply is not null)
        {
            json.WritePropertyName(Reply);
            json.WriteRawValue(reply);
        }
    });

    /// <returns>The reply that came with the answer, if one did.</returns>
    public static byte[]? ReadReply(byte[] answer)
    {
        using var document = JsonDocument.Parse(answer, Strict);
        return document.RootElement.TryGetProperty(Reply, out var reply) ? System.Text.Encoding.UTF8.GetBytes(reply.GetRawText()) : null;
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
