using System.Globalization;

namespace Meadowlark.Foundation.Actors;

/// <summary>How the types a key may be are written, for generated kinds.</summary>
/// <remarks>Static: a lookup table of immutable values, and a function that builds on them.</remarks>
public static class ActorKeys
{
    /// <summary>Gets how a string is written.</summary>
    public static ActorKey<string> OfString { get; } = new(key => key, text => text);

    /// <summary>Gets how a GUID is written: in lowercase, with hyphens.</summary>
    public static ActorKey<Guid> OfGuid { get; } = new(key => key.ToString("D"), Guid.Parse);

    /// <summary>Gets how a 32-bit integer is written.</summary>
    public static ActorKey<int> OfInt32 { get; } = new(
        key => key.ToString(CultureInfo.InvariantCulture), text => int.Parse(text, CultureInfo.InvariantCulture));

    /// <summary>Gets how a 64-bit integer is written.</summary>
    public static ActorKey<long> OfInt64 { get; } = new(
        key => key.ToString(CultureInfo.InvariantCulture), text => long.Parse(text, CultureInfo.InvariantCulture));

    /// <summary>Makes how a record of one value is written: as that value.</summary>
    /// <typeparam name="TKey">The record.</typeparam>
    /// <typeparam name="TValue">The value's type.</typeparam>
    /// <param name="value">How the value is written.</param>
    /// <param name="unwrap">Gets the value of a key.</param>
    /// <param name="wrap">Makes the key of a value.</param>
    /// <returns>The key.</returns>
    public static ActorKey<TKey> Of<TKey, TValue>(ActorKey<TValue> value, Func<TKey, TValue> unwrap, Func<TValue, TKey> wrap) =>
        new(key => value.Write(unwrap(key)), text => wrap(value.Read(text)));
}
