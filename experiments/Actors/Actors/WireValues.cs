using System.Globalization;
using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>How the types a message may hold are written, for generated codecs.</summary>
/// <remarks>Static: a lookup table of immutable values, and functions that build on them.</remarks>
public static class WireValues
{
    /// <summary>Gets how a string is written.</summary>
    public static IWireValue<string> OfString { get; } = WireValue<string>.Of(
        (json, value) => json.WriteStringValue(value),
        json => json.GetString() ?? throw new FormatException("Expected a string, but was given null."));

    /// <summary>Gets how a boolean is written.</summary>
    public static IWireValue<bool> OfBoolean { get; } = WireValue<bool>.Of((json, value) => json.WriteBooleanValue(value), json => json.GetBoolean());

    /// <summary>Gets how a 32-bit integer is written.</summary>
    public static IWireValue<int> OfInt32 { get; } = WireValue<int>.Of((json, value) => json.WriteNumberValue(value), json => json.GetInt32());

    /// <summary>Gets how a 64-bit integer is written.</summary>
    public static IWireValue<long> OfInt64 { get; } = WireValue<long>.Of((json, value) => json.WriteNumberValue(value), json => json.GetInt64());

    /// <summary>Gets how a double is written.</summary>
    public static IWireValue<double> OfDouble { get; } = WireValue<double>.Of((json, value) => json.WriteNumberValue(value), json => json.GetDouble());

    /// <summary>Gets how a decimal is written.</summary>
    public static IWireValue<decimal> OfDecimal { get; } = WireValue<decimal>.Of((json, value) => json.WriteNumberValue(value), json => json.GetDecimal());

    /// <summary>Gets how a GUID is written.</summary>
    public static IWireValue<Guid> OfGuid { get; } = WireValue<Guid>.Of((json, value) => json.WriteStringValue(value), json => json.GetGuid());

    /// <summary>Gets how an instant is written.</summary>
    public static IWireValue<DateTimeOffset> OfDateTimeOffset { get; } =
        WireValue<DateTimeOffset>.Of((json, value) => json.WriteStringValue(value), json => json.GetDateTimeOffset());

    /// <summary>Gets how a duration is written.</summary>
    public static IWireValue<TimeSpan> OfTimeSpan { get; } = new WireValue<TimeSpan>(
        (writer, value) => writer.Json.WriteStringValue(value.ToString("c", CultureInfo.InvariantCulture)),
        reader => TimeSpan.ParseExact(OfString.Read(reader), "c", CultureInfo.InvariantCulture));

    /// <summary>Makes how an enum is written: by its value's name.</summary>
    /// <typeparam name="T">The enum.</typeparam>
    /// <returns>The wire value.</returns>
    public static IWireValue<T> Enum<T>()
        where T : struct, Enum => new WireValue<T>(
            (writer, value) => writer.Json.WriteStringValue(System.Enum.GetName(value)
                ?? throw new ArgumentOutOfRangeException(nameof(value), value, $"Expected a named value of {typeof(T).Name}.")),
            reader =>
            {
                var name = OfString.Read(reader);
                var index = Array.IndexOf(System.Enum.GetNames<T>(), name);
                return index >= 0
                    ? System.Enum.GetValues<T>()[index]
                    : throw new FormatException($"Expected one of [{string.Join(", ", System.Enum.GetNames<T>())}], but was given '{name}'.");
            });

    /// <summary>Makes how a reference that may be null is written.</summary>
    /// <typeparam name="T">The reference's type.</typeparam>
    /// <param name="inner">How it is written when not null.</param>
    /// <returns>The wire value.</returns>
    public static IWireValue<T?> Optional<T>(IWireValue<T> inner)
        where T : class => new WireValue<T?>(
            (writer, value) => WriteOptional(writer, value is not null, () => inner.Write(writer, value!)), // Called only when it is not null.
            reader => reader.Json.ValueKind == JsonValueKind.Null ? null : inner.Read(reader),
            isOptional: true);

    /// <summary>Makes how a value that may be null is written.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="inner">How it is written when not null.</param>
    /// <returns>The wire value.</returns>
    public static IWireValue<T?> OptionalValue<T>(IWireValue<T> inner)
        where T : struct => new WireValue<T?>(
            (writer, value) => WriteOptional(writer, value.HasValue, () => inner.Write(writer, value.GetValueOrDefault())),
            reader => reader.Json.ValueKind == JsonValueKind.Null ? null : inner.Read(reader),
            isOptional: true);

    /// <summary>Makes how a list is written.</summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <param name="item">How each item is written.</param>
    /// <returns>The wire value.</returns>
    public static IWireValue<IReadOnlyList<T>> List<T>(IWireValue<T> item) => new WireValue<IReadOnlyList<T>>(
        (writer, value) =>
        {
            writer.Json.WriteStartArray();
            foreach (var each in value)
            {
                item.Write(writer, each);
            }

            writer.Json.WriteEndArray();
        },
        reader => [.. reader.Json.EnumerateArray().Select(each => item.Read(reader.At(each)))]);

    /// <summary>Makes how a reply channel is written: as an address the actor's process sends the reply to.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="reply">How the reply is written.</param>
    /// <returns>The wire value.</returns>
    public static IWireValue<IReplyTo<TReply>> ReplyTo<TReply>(IWireValue<TReply> reply) => new WireValue<IReplyTo<TReply>>(
        (writer, value) => writer.Json.WriteStringValue(writer.Replies.Export(value, reply)),
        reader => reader.Replies.Import(OfString.Read(reader), reply));

    private static void WriteOptional(WireWriter writer, bool hasValue, Action write)
    {
        if (hasValue)
        {
            write();
        }
        else
        {
            writer.Json.WriteNullValue();
        }
    }
}
