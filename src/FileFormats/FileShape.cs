using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Meadowlark.Foundation.FileFormats;

/// <summary>Provides a method that checks a document against the members of its target type and reports every difference.</summary>
/// <remarks>The serializer makes the same checks, but stops at the first failure.</remarks>
internal static class FileShape
{
    /// <summary>Checks a whole document.</summary>
    /// <param name="document">The document to check.</param>
    /// <param name="type">The type the document is deserialized to.</param>
    /// <param name="options">The serializer options the document is read with.</param>
    /// <param name="problems">The collection each difference is added to.</param>
    public static void Check(JsonObject document, Type type, JsonSerializerOptions options, FileProblems problems) =>
        Check(document, type, path: string.Empty, options, problems);

    private static void Check(JsonNode node, Type type, string path, JsonSerializerOptions options, FileProblems problems)
    {
        var shape = options.GetTypeInfo(Nullable.GetUnderlyingType(type) ?? type);

        switch (shape.Kind)
        {
            case JsonTypeInfoKind.Object when node is JsonObject stated:
                Members(stated, shape, path, options, problems);
                break;

            case JsonTypeInfoKind.Enumerable when node is JsonArray list:
                foreach (var (index, entry) in list.Index())
                {
                    Value(entry, shape.ElementType!, FormattableString.Invariant($"{path}[{index}]"), options, problems); // A list has an element type.
                }

                break;

            case JsonTypeInfoKind.Dictionary when node is JsonObject map:
                foreach (var (key, entry) in map)
                {
                    Value(entry, shape.ElementType!, $"{path}['{key}']", options, problems); // A map has an element type.
                }

                break;

            case JsonTypeInfoKind.None when Reads(node, shape):
                problems.AddUnless(node is not JsonValue leaf || !leaf.TryGetValue<string>(out var text) || !string.IsNullOrWhiteSpace(text), path, "is blank");
                break;

            default:
                problems.Add(path, $"is {node.ToJsonString()}, and it takes {Wanted(shape)}");
                break;
        }
    }

    private static void Value(JsonNode? node, Type type, string path, JsonSerializerOptions options, FileProblems problems)
    {
        if (node is null)
        {
            problems.Add(path, "is null");
        }
        else
        {
            Check(node, type, path, options, problems);
        }
    }

    /// <summary>Checks an object's members, after resolving its derived type if the type is polymorphic.</summary>
    private static void Members(JsonObject stated, JsonTypeInfo shape, string path, JsonSerializerOptions options, FileProblems problems)
    {
        string? chooser = null;

        if (shape.PolymorphismOptions is { } family)
        {
            chooser = family.TypeDiscriminatorPropertyName;

            var kind = stated[chooser];

            if (family.DerivedTypes.FirstOrDefault(derived => Chooses(kind, derived.TypeDiscriminator)) is not { DerivedType: { } chosen })
            {
                problems.Add(
                    Under(path, chooser),
                    $"is {(kind is null ? "missing" : kind.ToJsonString())}, and it is one of {string.Join(", ", family.DerivedTypes.Select(derived => derived.TypeDiscriminator))}");

                return;
            }

            shape = options.GetTypeInfo(chosen);
        }

        // A member with no setter and no constructor parameter is worked out from the others, so a file cannot state it.
        var members = shape.Properties
            .Where(member => member.Set is not null || member.AssociatedParameter is not null)
            .ToDictionary(member => member.Name, StringComparer.Ordinal);

        foreach (var (name, value) in stated)
        {
            if (string.Equals(name, chooser, StringComparison.Ordinal))
            {
                continue;
            }

            if (!members.TryGetValue(name, out var member))
            {
                problems.Add(Under(path, name), $"is not a member here; the members are {string.Join(", ", members.Keys)}");
            }
            else if (value is not null)
            {
                Check(value, member.PropertyType, Under(path, name), options, problems);
            }
            else if (!TakesNull(member))
            {
                problems.Add(Under(path, name), "is null");
            }
        }

        foreach (var member in members.Values.Where(member => Required(member) && !stated.ContainsKey(member.Name)))
        {
            problems.Add(Under(path, member.Name), "is missing");
        }
    }

    // A family tells its shapes apart by text or by whole numbers.
    private static bool Chooses(JsonNode? kind, object? discriminator) => kind is JsonValue value && discriminator switch
    {
        string word => value.TryGetValue<string>(out var stated) && string.Equals(stated, word, StringComparison.Ordinal),
        int number => value.TryGetValue<int>(out var stated) && stated == number,
        _ => false,
    };

    private static bool Required(JsonPropertyInfo member) =>
        member.IsRequired || member.AssociatedParameter is { HasDefaultValue: false, IsMemberInitializer: false } || StructStates(member);

    /// <summary>Determines whether a struct's constructor requires this member.</summary>
    /// <remarks>The serializer creates a struct empty and sets its members, so a missing member would read as its default.</remarks>
    private static bool StructStates(JsonPropertyInfo member) =>
        member is { DeclaringType.IsValueType: true, AttributeProvider: PropertyInfo property } &&
        member.DeclaringType.GetConstructors().SelectMany(constructor => constructor.GetParameters()).Any(parameter =>
            !parameter.HasDefaultValue && string.Equals(parameter.Name, property.Name, StringComparison.Ordinal));

    private static bool TakesNull(JsonPropertyInfo member) =>
        (!member.PropertyType.IsValueType || Nullable.GetUnderlyingType(member.PropertyType) is not null) &&
        (member.AssociatedParameter is { IsMemberInitializer: false } parameter ? parameter.IsNullable : member.IsSetNullable);

    private static bool Reads(JsonNode node, JsonTypeInfo shape)
    {
        try
        {
            return node.Deserialize(shape) is not null;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            // A converter that asks for a number where the file states text throws this one.
            return false;
        }
    }

    private static string Wanted(JsonTypeInfo shape) => shape switch
    {
        { Kind: JsonTypeInfoKind.Object or JsonTypeInfoKind.Dictionary } => "an object",
        { Kind: JsonTypeInfoKind.Enumerable } => "a list",
        { Type.IsEnum: true } => $"one of {string.Join(", ", Enum.GetValues(shape.Type).Cast<object>().Select(FileJson.NameOf).Distinct(StringComparer.Ordinal))}",
        { Type: var type } when type == typeof(string) => "text",
        { Type: var type } when type == typeof(bool) => "true or false",
        { Type: var type } when type == typeof(double) || type == typeof(float) || type == typeof(decimal) => "a number",
        { Type: var type } when type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte) => "a whole number",
        _ => $"a value of the type {shape.Type.Name}",
    };

    private static string Under(string path, string member) => path.Length == 0 ? member : $"{path}.{member}";
}
