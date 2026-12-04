using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Meadowlark.Foundation.Web;

/// <summary>What every problem answer has in common, whoever wrote it: ASP.NET, an endpoint or the exception handler.</summary>
/// <remarks>Static because it holds only the callback given to ASP.NET's options.</remarks>
internal static class ProblemShape
{
    /// <summary>Names each field of a validation problem as the JSON it was read from does, such as <c>items[0].name</c>.</summary>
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

    /// <summary><c>Customer.Name</c> as <c>customer.name</c>, and <c>Items[0].Name</c> as <c>items[0].name</c>.</summary>
    internal static string JsonPath(string field) =>
        string.Join('.', field.Split('.').Select(segment =>
        {
            var index = segment.IndexOf('[', StringComparison.Ordinal);
            return index < 0
                ? JsonNamingPolicy.CamelCase.ConvertName(segment)
                : JsonNamingPolicy.CamelCase.ConvertName(segment[..index]) + segment[index..];
        }));
}
