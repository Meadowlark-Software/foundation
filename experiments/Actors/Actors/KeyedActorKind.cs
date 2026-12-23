namespace Meadowlark.Foundation.Actors;

/// <summary>A kind of actor found by a key of one type, so that another kind's key does not compile.</summary>
/// <typeparam name="TMessage">The kind's protocol.</typeparam>
/// <typeparam name="TKey">The key's type.</typeparam>
/// <remarks>The generator makes one for each union marked with <see cref="WireProtocolAttribute{TKey}"/>, as its static <c>Kind</c>.</remarks>
public sealed class ActorKind<TMessage, TKey> : ActorKind<TMessage>
{
    private readonly ActorKey<TKey> _key;

    /// <summary>Initializes a new instance of the <see cref="ActorKind{TMessage, TKey}"/> class.</summary>
    /// <param name="name">The kind's name.</param>
    /// <param name="key">How its keys are written.</param>
    /// <param name="wire">How its messages are written.</param>
    /// <param name="replies">How the replies to its requests are written.</param>
    /// <param name="stream">The name of the stream whose events are among its messages, if any are.</param>
    public ActorKind(string name, ActorKey<TKey> key, IWireValue<TMessage> wire, WireReplies replies, string? stream = null)
        : base(name, wire, replies)
    {
        _key = key;
        Stream = stream;
    }

    /// <summary>Makes a kind of the same messages under another name, whose actors are others than this one's.</summary>
    /// <param name="name">The name: lowercase letters, digits, and hyphens.</param>
    /// <returns>The kind.</returns>
    /// <remarks>
    /// Serve a projection as another kind to work it out again from the first event, such as after a fix, while the old one still
    /// answers. Every node must be given the same name.
    /// </remarks>
    /// <exception cref="ArgumentException">The name has other characters, or none.</exception>
    public ActorKind<TMessage, TKey> As(string name) => name.Length > 0 && name.All(each => char.IsAsciiLetterLower(each) || char.IsAsciiDigit(each) || each == '-')
        ? new ActorKind<TMessage, TKey>(name: name, key: _key, wire: Wire, replies: Replies, stream: Stream)
        : throw new ArgumentException($"A kind's name must be lowercase letters, digits, and hyphens, but was '{name}'.", nameof(name));

    /// <summary>Writes a key as text, such as for the subject a command is published to.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentException">The key is empty or contains <c>/</c>, which separates it from the kind.</exception>
    public string EncodeKey(TKey key) => _key.Write(key) is { } text && IsName(text)
        ? text
        : throw new ArgumentException($"A key of '{Name}' must be non-empty and contain no '/', but was '{key}'.", nameof(key));

    /// <summary>Reads a key from text.</summary>
    /// <param name="text">The text, exactly as <see cref="EncodeKey"/> writes it.</param>
    /// <returns>The key, or what is wrong with the text.</returns>
    public DecodeOutcome<TKey> DecodeKey(string text)
    {
        if (!IsName(text))
        {
            return new DecodeOutcome<TKey>.Malformed($"A key of '{Name}' must be non-empty and contain no '/', but was '{text}'.");
        }

        try
        {
            return new DecodeOutcome<TKey>.Decoded(_key.Read(text));
        }
        catch (Exception error) when (error is FormatException or OverflowException)
        {
            return new DecodeOutcome<TKey>.Malformed($"'{text}' is not a key of '{Name}'. {error.Message}");
        }
    }

    private static bool IsName(string text) => text.Length > 0 && !text.Contains('/', StringComparison.Ordinal);
}
