using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Meadowlark.Foundation.Web;

// Static because it holds only factory methods, like TypedResults.

/// <summary>
/// Provides problem details results for expected failures, with codes for the client to word in its own messages.
/// </summary>
public static class Problems
{
    /// <summary>The name of the problem member that identifies the failure, such as <c>orderShipped</c>.</summary>
    public const string CodeMember = "code";

    /// <summary>
    /// The name of the 429 or 503 problem member that gives the seconds to wait before retrying, as the <c>Retry-After</c>
    /// header does.
    /// </summary>
    /// <remarks>It is absent when there is no wait to give, such as when the concurrency limit was reached.</remarks>
    public const string RetryAfterSecondsMember = "retryAfterSeconds";

    /// <summary>Creates a problem result with a status code and a failure code.</summary>
    /// <param name="statusCode">The HTTP status code, such as 409.</param>
    /// <param name="code">The failure code, such as <c>orderShipped</c>.</param>
    /// <returns>The problem result.</returns>
    public static ProblemHttpResult Failed(int statusCode, string code) =>
        TypedResults.Problem(statusCode: statusCode, extensions: new Dictionary<string, object?> { [CodeMember] = code });

    /// <summary>Creates a 400 validation problem result with a code for each invalid field.</summary>
    /// <param name="errors">
    /// The invalid fields and their codes, such as <c>("email", "taken")</c>. A field is named by its JSON path, such as
    /// <c>items[0].name</c>, and may appear more than once.
    /// </param>
    /// <returns>The validation problem result.</returns>
    public static ValidationProblem Invalid(params IEnumerable<(string Field, string Code)> errors) =>
        TypedResults.ValidationProblem(errors
            .GroupBy(error => error.Field, StringComparer.Ordinal)
            .ToDictionary(field => field.Key, field => field.Select(error => error.Code).ToArray(), StringComparer.Ordinal));
}
