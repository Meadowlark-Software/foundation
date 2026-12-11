using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meadowlark.Foundation.Platform;

/// <summary>
/// The JSON settings every Meadowlark application reads and writes with: the web defaults, camelCase names read without
/// regard to case, and three more. A positional record whose JSON leaves out a constructor parameter is refused, where
/// System.Text.Json would fill it with its type's default, such as a price of 0. A number is read only from a number, not
/// from a string. An enum is written by its name, as <c>"Pending"</c> rather than <c>1</c>.
/// </summary>
/// <remarks>
/// <c>Meadowlark.Foundation.Web</c> applies them to request and response bodies, so a data file a repository keeps, read
/// with <see cref="Options"/>, follows the same rules as its API.
/// </remarks>
public static class JsonDefaults
{
    /// <summary>Options with these settings, read-only so that no caller changes them for the rest.</summary>
    public static JsonSerializerOptions Options { get; } = Create();

    /// <summary>Applies these settings to <paramref name="options"/>, such as the options ASP.NET Core serializes with.</summary>
    /// <param name="options">The options to change.</param>
    /// <param name="enumNaming">
    /// How an enum's names are written, such as <see cref="JsonNamingPolicy.CamelCase"/> for <c>"pending"</c>; null writes
    /// them as C# does.
    /// </param>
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
