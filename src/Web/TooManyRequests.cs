using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

/// <summary>The answer to a request past a limit: 429, saying when to try again in the header and in the problem's body.</summary>
/// <remarks>Static because it holds only the answer, which both the rate limits and the client's files give.</remarks>
internal static class TooManyRequests
{
    public static async ValueTask AnswerAsync(HttpContext context, RateLimitLease lease)
    {
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        var problem = new ProblemDetails { Status = StatusCodes.Status429TooManyRequests };

        // a limit of requests at once has no time to give: a place frees when another request ends
        if (lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            var seconds = (int)Math.Ceiling(retryAfter.TotalSeconds);
            context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
            problem.Extensions[Problems.RetryAfterSecondsMember] = seconds;
        }

        await context.RequestServices.GetRequiredService<IProblemDetailsService>()
            .WriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem })
            .ConfigureAwait(false);
    }
}
