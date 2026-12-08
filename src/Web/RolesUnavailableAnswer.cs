using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// The answer to a request that needs its person's roles when they could not be found out: 503, as a problem whose code
/// is <see cref="PersonRolesUnavailableException.ProblemCode"/>, with <c>Retry-After</c> when the roles source gave one.
/// </summary>
/// <remarks>Static because it holds only the answer, which both authorization and the session give.</remarks>
internal static class RolesUnavailableAnswer
{
    /// <summary>The problem, after setting the status and <c>Retry-After</c> on <paramref name="context"/>'s answer.</summary>
    public static ProblemDetails Problem(HttpContext context, PersonRolesUnavailable unavailable)
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Extensions = { [Problems.CodeMember] = PersonRolesUnavailableException.ProblemCode },
        };

        if (unavailable.RetryAfter is { } retryAfter)
        {
            var seconds = (int)Math.Ceiling(retryAfter.TotalSeconds);
            context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
            problem.Extensions[Problems.RetryAfterSecondsMember] = seconds;
        }

        return problem;
    }

    public static async Task AnswerAsync(HttpContext context, PersonRolesUnavailable unavailable) =>
        await context.RequestServices.GetRequiredService<IProblemDetailsService>()
            .WriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = Problem(context, unavailable) })
            .ConfigureAwait(false);
}
