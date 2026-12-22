using System.Net;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace Meadowlark.Foundation.Http;

// Static because it only computes the retry strategy from its arguments.
internal static class SourceRetries
{
    public static HttpRetryStrategyOptions Create(SourceClientOptions options, TimeProvider time)
    {
        var retries = new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = options.Retries,
            Delay = options.RetryDelay,
            MaxDelay = options.LongestRetryDelay,
            BackoffType = DelayBackoffType.Exponential,

            // The library's defaults also retry 408 and 429, which are refusals, and wait as long as any Retry-After says.
            ShouldHandle = attempt => ValueTask.FromResult(MayPass(attempt.Outcome, options.LongestRetryDelay, time)),
            DelayGenerator = attempt => ValueTask.FromResult(WaitAskedFor(attempt.Outcome.Result, time)),
        };

        // Sending one of these again could do its work twice.
        retries.DisableForUnsafeHttpMethods();
        return retries;
    }

    private static bool MayPass(Outcome<HttpResponseMessage> outcome, TimeSpan longestWait, TimeProvider time) =>
        outcome.Exception is HttpRequestException
        || (outcome.Result?.StatusCode >= HttpStatusCode.InternalServerError && !(WaitAskedFor(outcome.Result, time) > longestWait));

    // Null leaves the wait to the backoff, as does a date already past.
    private static TimeSpan? WaitAskedFor(HttpResponseMessage? response, TimeProvider time)
    {
        var asked = response?.Headers.RetryAfter;
        var wait = asked?.Delta ?? (asked?.Date - time.GetUtcNow());
        return wait > TimeSpan.Zero ? wait : null;
    }
}
