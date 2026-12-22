using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>Writes a message as JSON for generated codecs.</summary>
public sealed class WireWriter
{
    internal WireWriter(Utf8JsonWriter json, IReplyDirectory replies)
    {
        Json = json;
        Replies = replies;
    }

    /// <summary>Gets the JSON being written.</summary>
    public Utf8JsonWriter Json { get; }

    internal IReplyDirectory Replies { get; }

    /// <summary>Writes one property of an object.</summary>
    /// <typeparam name="T">The property's type.</typeparam>
    /// <param name="name">Its name.</param>
    /// <param name="value">Its value.</param>
    /// <param name="wire">How it is written.</param>
    public void Field<T>(string name, T value, IWireValue<T> wire)
    {
        Json.WritePropertyName(name);
        wire.Write(this, value);
    }

    /// <summary>Writes a case of a union: an object whose one property is named for the case.</summary>
    /// <typeparam name="T">The case's type.</typeparam>
    /// <param name="name">The case's name.</param>
    /// <param name="value">The case.</param>
    /// <param name="wire">How it is written.</param>
    public void Case<T>(string name, T value, IWireValue<T> wire)
    {
        Json.WriteStartObject();
        Field(name, value, wire);
        Json.WriteEndObject();
    }
}
