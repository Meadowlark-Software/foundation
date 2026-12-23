using System.Diagnostics.CodeAnalysis;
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
    /// <remarks>They read types by reflection, so an app published with trimming or native AOT cannot use them.</remarks>
    public static JsonSerializerOptions Options
    {
        [RequiresUnreferencedCode(ByReflection)]
        [RequiresDynamicCode(ByReflection)]
        get => Reflected.Options;
    }

    private const string ByReflection = "Reads and writes types by reflection. Use a JsonSerializerContext instead.";

    /// <summary>Applies these settings to existing serializer options.</summary>
    /// <param name="options">The options to change.</param>
    /// <param name="enumNaming">The naming policy for enum values, or <see langword="null"/> to write them as declared.</param>
    [UnconditionalSuppressMessage(
        "AOT",
        "IL3050",
        Justification = "Native code has the converter of each enum in a source-generated context, and only those enums can be written there.")]
    public static void Apply(JsonSerializerOptions options, JsonNamingPolicy? enumNaming = null)
    {
        options.RespectRequiredConstructorParameters = true;
        options.NumberHandling = JsonNumberHandling.Strict;
        options.Converters.Add(new JsonStringEnumConverter(enumNaming));
    }

    // Apart, so that applying the settings to other options does not create these.
    [RequiresUnreferencedCode(ByReflection)]
    [RequiresDynamicCode(ByReflection)]
    private static class Reflected
    {
        public static JsonSerializerOptions Options { get; } = Create();

        private static JsonSerializerOptions Create()
        {
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            Apply(options);
            options.MakeReadOnly(populateMissingResolver: true);
            return options;
        }
    }
}
