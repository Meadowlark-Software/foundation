using System.Buffers;
using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>A kind of actor found by key in any process: its name, and how its messages cross between them.</summary>
/// <typeparam name="TMessage">The kind's protocol.</typeparam>
/// <remarks>The generator makes one for each union marked with <see cref="WireProtocolAttribute"/>, as its static <c>Kind</c>.</remarks>
public sealed class ActorKind<TMessage>
{
    /// <summary>Initializes a new instance of the <see cref="ActorKind{TMessage}"/> class.</summary>
    /// <param name="name">The kind's name.</param>
    /// <param name="wire">How its messages are written.</param>
    /// <param name="replies">How the replies to its requests are written.</param>
    public ActorKind(string name, IWireValue<TMessage> wire, WireReplies replies)
    {
        Name = name;
        Wire = wire;
        Replies = replies;
    }

    /// <summary>Gets the kind's name.</summary>
    public string Name { get; }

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
