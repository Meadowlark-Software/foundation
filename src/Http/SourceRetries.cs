using System.Net;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace Meadowlark.Foundation.Http;

// Static because it only computes its result from its arguments.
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

            // The library's defaults also retry 408 and 429, which are refusals, and wait as long as any Retry-After asks.
            ShouldHandle = attempt => ValueTask.FromResult(MayPass(attempt.Outcome, options.LongestRetryDelay, time)),
            DelayGenerator = attempt => ValueTask.FromResult(WaitAskedFor(attempt.Outcome.Result, time)),
        };

        // Repeating an unsafe request could apply its change twice.
        retries.DisableForUnsafeHttpMethods();
        return retries;
    }

    private static bool MayPass(Outcome<HttpResponseMessage> outcome, TimeSpan longestWait, TimeProvider time) =>
        outcome.Exception is HttpRequestException { HttpRequestError: not HttpRequestError.ConfigurationLimitExceeded }
        || (outcome.Result?.StatusCode >= HttpStatusCode.InternalServerError && !(WaitAskedFor(outcome.Result, time) > longestWait));

    // Null, also returned for a date in the past, leaves the wait to the backoff.
    private static TimeSpan? WaitAskedFor(HttpResponseMessage? response, TimeProvider time)
    {
        var asked = response?.Headers.RetryAfter;
        var wait = asked?.Delta ?? (asked?.Date - time.GetUtcNow());
        return wait > TimeSpan.Zero ? wait : null;
    }
}
