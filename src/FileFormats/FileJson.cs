using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Meadowlark.Foundation.FileFormats;

/// <summary>Provides the JSON serializer options that files are read with.</summary>
/// <remarks>
/// Unlike <c>JsonDefaults</c> in <c>Meadowlark.Foundation.Platform</c>, these options reject an unknown member, because
/// a misspelled name is the most likely mistake in a handwritten file.
/// </remarks>
internal static class FileJson
{
    /// <summary>Gets the read-only serializer options.</summary>
    public static JsonSerializerOptions Options { get; } = Create();

    /// <summary>Gets an enum value as a file writes it.</summary>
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
