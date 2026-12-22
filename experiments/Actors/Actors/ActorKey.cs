namespace Meadowlark.Foundation.Actors;

/// <summary>How the keys of a kind are written as text, which names an actor's path, its saved state and its place.</summary>
/// <typeparam name="TKey">The key's type.</typeparam>
/// <remarks>The generator makes one for each kind, from <see cref="ActorKeys"/>.</remarks>
public sealed class ActorKey<TKey>
{
    private readonly Func<TKey, string?> _write;
    private readonly Func<string, TKey> _read;

    internal ActorKey(Func<TKey, string?> write, Func<string, TKey> read)
    {
        _write = write;
        _read = read;
    }

    /// <returns>The text, or <see langword="null"/> for a key that holds none, such as a struct never given a value.</returns>
    internal string? Write(TKey key) => _write(key);

    /// <summary>Reads a key, throwing <see cref="FormatException"/> or <see cref="OverflowException"/> when the text is not one.</summary>
    internal TKey Read(string text)
    {
        var key = _read(text);

        // Otherwise "042" and "42" would be two actors with one key.
        return _write(key) is var written && written == text
            ? key
            : throw new FormatException($"Expected the key '{written}', but it was written '{text}'.");
    }
}
