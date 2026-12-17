using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

// Static because extension methods must be.

/// <summary>Provides extension methods that cache endpoint responses on the server and in the browser.</summary>
public static class AnswerCacheEndpointConventionBuilderExtensions
{
    /// <summary>
    /// Caches each 200 response to GET and HEAD for <paramref name="duration"/> on the server, and tells the browser it may
    /// cache it as long with <c>Cache-Control: public, max-age</c>.
    /// </summary>
    /// <typeparam name="TBuilder">The type of the endpoint convention builder.</typeparam>
    /// <param name="builder">The endpoints to cache.</param>
    /// <param name="duration">How long to cache each response.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is less than one second.</exception>
    /// <remarks>
    /// <para>
    /// A request from a signed-in person, or a response that sets a cookie or is not a 200, is never cached. An endpoint
    /// that sets <c>Cache-Control</c> itself keeps its value, though the server may still cache its 200. The cache is limited
    /// by <c>OutputCache:SizeLimitMegabytes</c>, compares paths case-sensitively, and is kept by each process on its own. A
    /// cached response still counts toward the rate limits.
    /// Each origin that <c>AllowCrossOrigin</c> allows has its own copy, so one site's CORS headers are never replayed to
    /// another.
    /// </para>
    /// <para>
    /// <c>Cache-Control</c> is set when the endpoint returns, because the server copies the headers before the response
    /// starts. A result with no status, such as a file, counts as a 200; if the response then starts with another status,
    /// such as a redirect, the header is removed.
    /// </para>
    /// </remarks>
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
    /// Determines whether the result may be a 200: a returned value, or a result whose status is 200 or unset, unwrapping
    /// results such as <c>Results&lt;Ok&lt;T&gt;, NotFound&gt;</c> and <c>ActionResult&lt;T&gt;</c>.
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
