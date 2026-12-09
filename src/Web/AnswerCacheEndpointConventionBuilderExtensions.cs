using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

/// <summary>Keeps an endpoint's answers, on the server and in the browser, for a while.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class AnswerCacheEndpointConventionBuilderExtensions
{
    /// <summary>
    /// Keeps each successful answer of the endpoints for <paramref name="duration"/>: the server answers the same GET or
    /// HEAD from what it kept, within the <c>OutputCache:SizeLimitMegabytes</c> it may keep, and tells the browser it may
    /// keep the answer as long, with <c>Cache-Control: public, max-age</c>; a request from a signed-in person, or an
    /// answer that sets a cookie or is not a 200, is never kept, and an endpoint that sets <c>Cache-Control</c> itself
    /// keeps what it set. Each origin that <c>AllowCrossOrigin</c> lets read the answer has its own copy, so one site's
    /// CORS headers are never replayed to another.
    /// </summary>
    /// <remarks>
    /// <c>Cache-Control</c> is set as the endpoint returns, not as the answer starts, because the server copies the
    /// answer's headers to keep before then, and a copy without it would be replayed without it. A result that says no
    /// status, such as a file, is taken to be a 200; should the answer start with another status, such as a redirect's,
    /// the header is taken back then.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is under a second.</exception>
    public static TBuilder CacheAnswers<TBuilder>(this TBuilder builder, TimeSpan duration)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.FromSeconds(1));
        var cacheControl = $"public, max-age={((long)Math.Ceiling(duration.TotalSeconds)).ToString(CultureInfo.InvariantCulture)}";
        builder.CacheOutput(policy => policy.Expire(duration).VaryByValue(CrossOriginSettings.CacheKey));
        builder.AddEndpointFilter(async (context, next) =>
        {
            var result = await next(context).ConfigureAwait(false);
            var http = context.HttpContext;
            if ((HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method))
                && http.User.Identity?.IsAuthenticated is not true
                && http.Response.Headers.CacheControl.Count == 0
                && Succeeded(result))
            {
                http.Response.Headers.CacheControl = cacheControl;
                http.Response.OnStarting(() =>
                {
                    if (http.Response.StatusCode != StatusCodes.Status200OK && http.Response.Headers.CacheControl == cacheControl)
                    {
                        http.Response.Headers.CacheControl = default;
                    }

                    return Task.CompletedTask;
                });
            }

            return result;
        });
        return builder;
    }

    /// <summary>
    /// Whether the endpoint's result may be answered 200: a value it returns, or a result whose status is 200 or not
    /// said, such as a file's, within any result that wraps one, such as <c>Results&lt;Ok&lt;T&gt;, NotFound&gt;</c>, or a
    /// controller's <c>ActionResult&lt;T&gt;</c>.
    /// </summary>
    private static bool Succeeded(object? result)
    {
        while (result is INestedHttpResult or IConvertToActionResult)
        {
            result = result switch
            {
                INestedHttpResult nested => nested.Result,
                IConvertToActionResult convertible => convertible.Convert(),
                _ => result,
            };
        }

        return result switch
        {
            IStatusCodeHttpResult { StatusCode: not null and not StatusCodes.Status200OK } => false,
            IStatusCodeActionResult { StatusCode: not null and not StatusCodes.Status200OK } => false,
            _ => true,
        };
    }
}
