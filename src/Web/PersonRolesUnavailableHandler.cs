using System.Globalization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Answers a request whose person's roles could not be found out 503, as a problem whose code is
/// <see cref="PersonRolesUnavailableException.ProblemCode"/>, with <c>Retry-After</c> when the roles source gave one.
/// </summary>
/// <remarks>
/// The exception comes from authentication, before authorization decides, so no request that needs someone signed in
/// goes on without the roles: a check that refuses a person for a role they have, such as <c>suspended</c>, would
/// otherwise let them in while the roles are unknown.
/// </remarks>
internal sealed class PersonRolesUnavailableHandler : IExceptionHandler
{
    /// <summary>The longest wait said, a day, so a mistaken one does not overflow the header.</summary>
    internal static readonly TimeSpan LongestRetryAfter = TimeSpan.FromDays(1);

    private readonly IProblemDetailsService _problems;

    public PersonRolesUnavailableHandler(IProblemDetailsService problems)
    {
        _problems = problems;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not PersonRolesUnavailableException unavailable)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Extensions = { [Problems.CodeMember] = PersonRolesUnavailableException.ProblemCode },
        };

        if (unavailable.RetryAfter is { } retryAfter)
        {
            var seconds = (int)Math.Ceiling((retryAfter < LongestRetryAfter ? retryAfter : LongestRetryAfter).TotalSeconds);
            httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
            problem.Extensions[Problems.RetryAfterSecondsMember] = seconds;
        }

        return await _problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem, Exception = exception })
            .ConfigureAwait(false);
    }
}
