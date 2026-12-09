using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// The answers an endpoint gives for an expected failure, as problem details with codes the client words in its own
/// messages, rather than sentences in the server's language.
/// </summary>
/// <remarks>Static because it holds only factory methods, like <see cref="TypedResults"/>.</remarks>
public static class Problems
{
    /// <summary>The member of a problem that names the failure, such as <c>orderShipped</c>.</summary>
    public const string CodeMember = "code";

    /// <summary>
    /// The member of a 429 or 503 problem that says how many seconds to wait before asking again, as its <c>Retry-After</c>
    /// header does, for a client that reads only the body. Absent when there is no time to give, such as when the limit
    /// was on requests at once.
    /// </summary>
    public const string RetryAfterSecondsMember = "retryAfterSeconds";

    /// <summary>
    /// A failure with <paramref name="statusCode"/>, such as 409, named by <paramref name="code"/>, such as
    /// <c>orderShipped</c>, for the client to branch on.
    /// </summary>
    public static ProblemHttpResult Failed(int statusCode, string code) =>
        TypedResults.Problem(statusCode: statusCode, extensions: new Dictionary<string, object?> { [CodeMember] = code });

    /// <summary>
    /// A 400 naming what is wrong with each field, such as <c>("email", "taken")</c>. A field is named by its path in the
    /// request's JSON, such as <c>items[0].name</c>, and may have more than one code.
    /// </summary>
    public static ValidationProblem Invalid(params IEnumerable<(string Field, string Code)> errors) =>
        TypedResults.ValidationProblem(errors
            .GroupBy(error => error.Field, StringComparer.Ordinal)
            .ToDictionary(field => field.Key, field => field.Select(error => error.Code).ToArray(), StringComparer.Ordinal));
}
