using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web;

// Static because it holds only the callback given to ASP.NET's options.

/// <summary>Provides the customization applied to every problem response, whether ASP.NET, an endpoint, or a handler wrote it.</summary>
internal static partial class ProblemShape
{
    /// <summary>Renames each field of a validation problem to its JSON path, such as <c>items[0].name</c>.</summary>
    public static void Apply(ProblemDetailsContext context)
    {
        if (context.ProblemDetails is not HttpValidationProblemDetails validation || validation.Errors.Count == 0)
        {
            return;
        }

        // Two C# paths can have one JSON path, such as those of the dictionary keys "a].B" and "a].b".
        var named = validation.Errors
            .GroupBy(error => JsonPath(error.Key), StringComparer.Ordinal)
            .ToDictionary(field => field.Key, field => field.SelectMany(error => error.Value).Distinct(StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        validation.Errors.Clear();
        foreach (var (field, codes) in named)
        {
            validation.Errors[field] = codes;
        }
    }

    /// <summary>Converts a C# path to a JSON path, such as <c>Items[0].Name</c> to <c>items[0].name</c>.</summary>
    /// <remarks>What is in brackets stays as it is, because it may be a dictionary's key.</remarks>
    internal static string JsonPath(string field) =>
        NameOrKey().Replace(field, part => part.Value[0] == '[' ? part.Value : JsonNamingPolicy.CamelCase.ConvertName(part.Value));

    [GeneratedRegex(@"\[[^\]]*\]|[^.\[\]]+", RegexOptions.CultureInvariant)]
    private static partial Regex NameOrKey();
}
