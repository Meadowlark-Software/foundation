using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>Reads a message from JSON for generated codecs, refusing what it does not know.</summary>
public sealed class WireReader
{
    /// <summary>The property that says which version of a record this is. No property of a record can have this name.</summary>
    internal const string VersionName = "$version";

    internal WireReader(JsonElement json)
    {
        Json = json;
    }

    /// <summary>Gets the JSON being read.</summary>
    public JsonElement Json { get; }

    /// <summary>Gets the name of the union case this holds.</summary>
    public string CaseName => SingleProperty().Name;

    /// <summary>Reads the union case this holds.</summary>
    /// <typeparam name="T">The case's type.</typeparam>
    /// <param name="wire">How it is read.</param>
    /// <returns>The case.</returns>
    public T CaseValue<T>(IWireValue<T> wire) => wire.Read(new WireReader(SingleProperty().Value));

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

    /// <summary>Tells whether this was written by a record that another has taken the place of.</summary>
    /// <param name="version">Which version the record is now.</param>
    /// <returns><see langword="true"/> if it is of a version before that one.</returns>
    /// <exception cref="FormatException">It is of a later version, or of none there can be.</exception>
    public bool IsBefore(int version)
    {
        var written = Json.TryGetProperty(VersionName, out var value) ? value.GetInt32() : 1;
        return written >= 1 && written <= version
            ? written < version
            : throw new FormatException($"Expected version 1 to {version}, but was given {written}, which another build may know.");
    }

    /// <summary>Reads a record from what it was before.</summary>
    /// <typeparam name="TOld">The version before.</typeparam>
    /// <typeparam name="T">The record.</typeparam>
    /// <param name="wire">How the version before is read.</param>
    /// <returns>The record as it is now.</returns>
    public T Upgrade<TOld, T>(IWireValue<TOld> wire)
        where TOld : class
        where T : class, IUpgradedFrom<TOld, T> => T.From(wire.Read(this));

    /// <summary>Reads one property of an object. A missing one that may be null is null, so a record can gain one.</summary>
    /// <typeparam name="T">The property's type.</typeparam>
    /// <param name="name">Its name.</param>
    /// <param name="wire">How it is read.</param>
    /// <returns>Its value.</returns>
    public T Field<T>(string name, IWireValue<T> wire)
    {
        if (Json.TryGetProperty(name, out var value))
        {
            return wire.Read(new WireReader(value));
        }

        return wire is WireValue<T> { IsOptional: true }
            ? default! // An optional value's T is itself nullable, which the compiler cannot see here.
            : throw new FormatException($"Expected a property '{name}', but there is none.");
    }

    /// <summary>Makes the error for a union case this build does not know.</summary>
    /// <param name="known">The cases it knows.</param>
    /// <returns>The error.</returns>
    public FormatException UnknownCase(params ReadOnlySpan<string> known) =>
        new($"Expected one of the cases [{string.Join(", ", known)}], but was given '{CaseName}'.");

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
