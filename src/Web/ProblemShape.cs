using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web;

// Static because it holds only the callback given to ASP.NET's options.

/// <summary>Provides the customization applied to every problem response, whether ASP.NET, an endpoint, or a handler wrote it.</summary>
internal static class ProblemShape
{
    /// <summary>Renames each field of a validation problem to its JSON path, such as <c>items[0].name</c>.</summary>
    public static void Apply(ProblemDetailsContext context)
    {
        if (context.ProblemDetails is not HttpValidationProblemDetails validation || validation.Errors.Count == 0)
        {
            return;
        }

        var named = validation.Errors.ToDictionary(error => JsonPath(error.Key), error => error.Value, StringComparer.Ordinal);
        validation.Errors.Clear();
        foreach (var (field, codes) in named)
        {
            validation.Errors[field] = codes;
        }
    }

    /// <summary>Converts a C# path to a JSON path, such as <c>Items[0].Name</c> to <c>items[0].name</c>.</summary>
    internal static string JsonPath(string field) =>
        string.Join('.', field.Split('.').Select(segment =>
        {
            var index = segment.IndexOf('[', StringComparison.Ordinal);
            return index < 0
                ? JsonNamingPolicy.CamelCase.ConvertName(segment)
                : JsonNamingPolicy.CamelCase.ConvertName(segment[..index]) + segment[index..];
        }));
}
