using System.Buffers;
using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>A kind of actor found by key in any process: its name, and how its messages cross between them.</summary>
/// <typeparam name="TMessage">The kind's protocol.</typeparam>
/// <remarks>Always an <see cref="ActorKind{TMessage, TKey}"/>, which knows the type of its keys.</remarks>
public abstract class ActorKind<TMessage>
{
    private protected ActorKind(string name, IWireValue<TMessage> wire, WireReplies replies)
    {
        Name = name;
        Wire = wire;
        Replies = replies;
    }

    /// <summary>Gets the kind's name.</summary>
    public string Name { get; }

    /// <summary>Gets the name of the stream whose events are among the messages, if any are.</summary>
    internal string? Stream { get; private protected init; }

    internal IWireValue<TMessage> Wire { get; }

    internal WireReplies Replies { get; }

    /// <summary>Writes a message as JSON for a broker, such as a command another service publishes.</summary>
    /// <param name="message">The message. If it is a request, its reply goes nowhere.</param>
    /// <returns>The JSON, in UTF-8.</returns>
    public byte[] Encode(TMessage message)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer))
        {
            Wire.Write(new WireWriter(json), message);
        }

        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>Reads a message a broker brought.</summary>
    /// <param name="json">The JSON, in UTF-8.</param>
    /// <returns>The message, or what is wrong with it.</returns>
    public DecodeOutcome<TMessage> Decode(ReadOnlyMemory<byte> json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, WireFrame.Strict);
            return Decode(document.RootElement);
        }
        catch (JsonException error)
        {
            return new DecodeOutcome<TMessage>.Malformed(error.Message);
        }
    }

    internal DecodeOutcome<TMessage> Decode(JsonElement json)
    {
        try
        {
            return new DecodeOutcome<TMessage>.Decoded(Wire.Read(new WireReader(json)));
        }
#pragma warning disable CA1031 // The JSON is another process's, and a record's own constructor may refuse it with any exception.
        catch (Exception error)
#pragma warning restore CA1031
        {
            return new DecodeOutcome<TMessage>.Malformed(error.Message);
        }
    }
}
