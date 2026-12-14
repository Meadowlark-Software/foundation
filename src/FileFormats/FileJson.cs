using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Meadowlark.Foundation.FileFormats;

/// <summary>The JSON settings files are read with.</summary>
/// <remarks>
/// Stricter than the <c>JsonDefaults</c> of <c>Meadowlark.Foundation.Platform</c>, which an API reads requests with: a
/// member nobody knows is an error, since a misspelled name is the likeliest mistake in a file written by hand.
/// </remarks>
internal static class FileJson
{
    /// <summary>The settings, read-only.</summary>
    public static JsonSerializerOptions Options { get; } = Create();

    /// <summary>An enum's value as a file writes it.</summary>
    public static string NameOf(object value) =>
        JsonSerializer.SerializeToNode(value, value.GetType(), Options)!.GetValue<string>(); // A value is not null, and an enum is written as text.

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            AllowOutOfOrderMetadataProperties = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        };
        options.MakeReadOnly();
        return options;
    }
}
