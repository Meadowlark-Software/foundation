using Meadowlark.Foundation.Platform;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Meadowlark.Foundation.Web;

// Static because extension methods must be.

/// <summary>Provides extension methods that turn a <see cref="Page{T}"/> into an HTTP result.</summary>
public static class PageAnswerExtensions
{
    /// <summary>The <c>code</c> of the 400 problem returned for a bad cursor. The client should restart from the first page.</summary>
    public const string BadCursorCode = "badCursor";

    /// <summary>Creates a 200 result with the page, or a 400 problem if the page is <see langword="null"/>.</summary>
    /// <typeparam name="T">The type of the rows.</typeparam>
    /// <param name="page">
    /// The page, such as from <c>ToPageAsync</c> in <c>Meadowlark.Foundation.Persistence.Postgres</c>, or
    /// <see langword="null"/> if its cursor was not valid.
    /// </param>
    /// <returns>The page, or a problem whose <c>code</c> is <see cref="BadCursorCode"/>.</returns>
    public static Results<Ok<Page<T>>, ProblemHttpResult> OkOrBadCursor<T>(this Page<T>? page) => page.OkOrBadCursor(row => row);

    /// <summary>
    /// Creates a 200 result with the page's rows projected by <paramref name="selector"/>, or a 400 problem if the page is
    /// <see langword="null"/>.
    /// </summary>
    /// <typeparam name="T">The type of the rows.</typeparam>
    /// <typeparam name="TResult">The type of the projected rows.</typeparam>
    /// <param name="page">
    /// The page, such as from <c>ToPageAsync</c> in <c>Meadowlark.Foundation.Persistence.Postgres</c>, or
    /// <see langword="null"/> if its cursor was not valid.
    /// </param>
    /// <param name="selector">A transform function to apply to each row.</param>
    /// <returns>The projected page, or a problem whose <c>code</c> is <see cref="BadCursorCode"/>.</returns>
    /// <remarks>Behaves as <see cref="OkOrBadCursor{T}(Page{T})"/> otherwise.</remarks>
    public static Results<Ok<Page<TResult>>, ProblemHttpResult> OkOrBadCursor<T, TResult>(this Page<T>? page, Func<T, TResult> selector) =>
        page is null
            ? Problems.Failed(StatusCodes.Status400BadRequest, BadCursorCode)
            : TypedResults.Ok(page.Select(selector));
}
