using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Meadowlark.Foundation.Persistence.Postgres.Paging;

/// <summary>Answers a request with the page <c>ToPageAsync</c> read, so every API refuses a bad cursor alike.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class PageAnswerExtensions
{
    /// <summary>The code of the 400 problem a bad cursor is answered with, for the client to start again from the first page.</summary>
    public const string BadCursorCode = "badCursor";

    /// <summary>The member that names the failure, as <c>Problems.Failed</c> in <c>Meadowlark.Foundation.Web</c> writes it.</summary>
    private const string CodeMember = "code";

    /// <summary>
    /// 200 with the page, or 400 when it is null, as <c>ToPageAsync</c> gives for a cursor not written for its order: a
    /// problem whose <c>code</c> is <see cref="BadCursorCode"/>.
    /// </summary>
    public static Results<Ok<Page<T>>, ProblemHttpResult> OkOrBadCursor<T>(this Page<T>? page) => page.OkOrBadCursor(row => row);

    /// <summary>
    /// Answers as <see cref="OkOrBadCursor{T}(Page{T})"/> does, with each row turned into the API's own shape by
    /// <paramref name="selector"/>.
    /// </summary>
    public static Results<Ok<Page<TResult>>, ProblemHttpResult> OkOrBadCursor<T, TResult>(this Page<T>? page, Func<T, TResult> selector) =>
        page is null
            ? TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?> { [CodeMember] = BadCursorCode })
            : TypedResults.Ok(page.Select(selector));
}
