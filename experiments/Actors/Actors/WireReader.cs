using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>Reads a message from JSON for generated codecs, refusing what it does not know.</summary>
public sealed class WireReader
{
    internal WireReader(JsonElement json, IReplyDirectory replies)
    {
        Json = json;
        Replies = replies;
    }

    /// <summary>Gets the JSON being read.</summary>
    public JsonElement Json { get; }

    internal IReplyDirectory Replies { get; }

    /// <summary>Gets the name of the union case this holds.</summary>
    public string CaseName => SingleProperty().Name;

    /// <summary>Reads the union case this holds.</summary>
    /// <typeparam name="T">The case's type.</typeparam>
    /// <param name="wire">How it is read.</param>
    /// <returns>The case.</returns>
    public T CaseValue<T>(IWireValue<T> wire) => wire.Read(At(SingleProperty().Value));

    /// <summary>Refuses an object with a property not named here.</summary>
    /// <param name="names">The properties the type has.</param>
    public void ExpectOnly(params ReadOnlySpan<string> names)
    {
        foreach (var property in Json.EnumerateObject())
        {
            if (!names.Contains(property.Name))
            {
                throw new FormatException($"Expected only the properties [{string.Join(", ", names)}], but found '{property.Name}'.");
            }
        }
    }

    /// <summary>Reads one property of an object.</summary>
    /// <typeparam name="T">The property's type.</typeparam>
    /// <param name="name">Its name.</param>
    /// <param name="wire">How it is read.</param>
    /// <returns>Its value.</returns>
    public T Field<T>(string name, IWireValue<T> wire) => Json.TryGetProperty(name, out var value)
        ? wire.Read(At(value))
        : throw new FormatException($"Expected a property '{name}', but there is none.");

    /// <summary>Makes the error for a union case this build does not know.</summary>
    /// <param name="known">The cases it knows.</param>
    /// <returns>The error.</returns>
    public FormatException UnknownCase(params ReadOnlySpan<string> known) =>
        new($"Expected one of the cases [{string.Join(", ", known)}], but was given '{CaseName}'.");

    internal WireReader At(JsonElement json) => new(json, Replies);

    private JsonProperty SingleProperty()
    {
        using var properties = Json.EnumerateObject();
        if (properties.MoveNext())
        {
            var first = properties.Current;
            if (!properties.MoveNext())
            {
                return first;
            }
        }

        throw new FormatException($"Expected an object with one property, named for a case, but it has {Json.GetPropertyCount()}.");
    }
}
