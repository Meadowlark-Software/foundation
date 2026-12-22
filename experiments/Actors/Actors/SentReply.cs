using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>The reply to a request sent with <c>Send</c>, for generated code to read.</summary>
public sealed class SentReply
{
    private readonly UnsentMessage _sent;
    private readonly byte[] _reply;

    internal SentReply(UnsentMessage sent, byte[] reply)
    {
        _sent = sent;
        _reply = reply;
        Request = Read(sent.Json, message => message.CaseName);
    }

    /// <summary>Gets the kind of the actor that replied.</summary>
    public string Kind => _sent.Kind;

    /// <summary>Gets the name of the request's case.</summary>
    public string Request { get; }

    /// <summary>Reads the request.</summary>
    /// <typeparam name="TRequest">Its type.</typeparam>
    /// <param name="wire">How it is read.</param>
    /// <returns>The request, as it was sent.</returns>
    public TRequest ReadRequest<TRequest>(IWireValue<TRequest> wire) => Read(_sent.Json, message => message.CaseValue(wire));

    /// <summary>Reads the reply.</summary>
    /// <typeparam name="TReply">Its type.</typeparam>
    /// <param name="wire">How it is read.</param>
    /// <returns>The reply.</returns>
    public TReply ReadReply<TReply>(IWireValue<TReply> wire) => Read(_reply, wire.Read);

    /// <summary>Reads the key of the actor that replied.</summary>
    /// <typeparam name="TKey">Its type.</typeparam>
    /// <param name="key">How it is read.</param>
    /// <returns>The key.</returns>
    public TKey ReadKey<TKey>(ActorKey<TKey> key) => key.Read(_sent.Key);

    private static T Read<T>(byte[] json, Func<WireReader, T> read)
    {
        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        return read(new WireReader(document.RootElement));
    }
}
