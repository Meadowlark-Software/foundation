using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meadowlark.Foundation.Platform;

/// <summary>
/// Provides the JSON serializer settings Meadowlark applications use: the web defaults, plus required constructor
/// parameters, strict number handling, and enums written as strings.
/// </summary>
/// <remarks>
/// <c>Meadowlark.Foundation.Web</c> applies the same settings to request and response bodies, so a data file read with
/// <see cref="Options"/> follows the same rules as the API.
/// </remarks>
public static class JsonDefaults
{
    /// <summary>Gets read-only serializer options with these settings.</summary>
    public static JsonSerializerOptions Options { get; } = Create();

    /// <summary>Applies these settings to existing serializer options.</summary>
    /// <param name="options">The options to change.</param>
    /// <param name="enumNaming">The naming policy for enum values, or <see langword="null"/> to write them as declared.</param>
    public static void Apply(JsonSerializerOptions options, JsonNamingPolicy? enumNaming = null)
    {
        options.RespectRequiredConstructorParameters = true;
        options.NumberHandling = JsonNumberHandling.Strict;
        options.Converters.Add(new JsonStringEnumConverter(enumNaming));
    }

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Apply(options);
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
