using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

// Static because it holds only the response, which both the rate limits and the client's files give.

/// <summary>Provides the 429 response, with the wait in the <c>Retry-After</c> header and the problem body.</summary>
internal static class TooManyRequests
{
    public static async ValueTask AnswerAsync(HttpContext context, RateLimitLease lease)
    {
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        var problem = new ProblemDetails { Status = StatusCodes.Status429TooManyRequests };

        // The concurrency limit gives no wait, because a slot frees only when another request ends.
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
