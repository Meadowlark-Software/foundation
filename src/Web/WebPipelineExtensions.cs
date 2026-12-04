using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// The steps of a web API's request pipeline that every service shares. Each needs the services
/// <c>AddWebDefaults</c> registers.
/// </summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class WebPipelineExtensions
{
    /// <summary>The setting by which ASP.NET reads the forwarded headers itself, <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c>.</summary>
    private const string AspNetReadsForwardedHeaders = "FORWARDEDHEADERS_ENABLED";

    /// <summary>
    /// Takes the scheme and client address from listed proxies, warns about unlisted ones, and outside development tells
    /// browsers to use HTTPS only and marks every cookie Secure. Goes first, so every later step sees the request as the
    /// browser sent it.
    /// </summary>
    public static IApplicationBuilder UseTransportSecurity(this IApplicationBuilder app)
    {
        // When ASP.NET reads the headers itself, as Aspire has it do on Azure Container Apps, reading them again would take
        // an entry a browser wrote after the one the proxy added.
        var configuration = app.ApplicationServices.GetRequiredService<IConfiguration>();
        if (!string.Equals(configuration[AspNetReadsForwardedHeaders], "true", StringComparison.OrdinalIgnoreCase))
        {
            app.UseForwardedHeaders();
        }

        var unlistedProxies = app.ApplicationServices.GetRequiredService<UnlistedProxyWarning>();
        app.Use((context, next) =>
        {
            unlistedProxies.Check(context);
            return next(context);
        });

        if (!app.ApplicationServices.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            app.UseHsts();
            app.UseCookiePolicy(new CookiePolicyOptions { Secure = CookieSecurePolicy.Always });
        }

        return app;
    }

    /// <summary>
    /// Answers 403, and logs a warning, when a browser says a request that changes something (any method but GET, HEAD,
    /// OPTIONS and TRACE) came from anywhere but the site's own pages. Goes before routing, so no endpoint, sign-in or
    /// rate limit sees it.
    /// </summary>
    public static IApplicationBuilder UseCrossSiteProtection(this IApplicationBuilder app)
    {
        var logger = app.ApplicationServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(CrossSiteRequestGuard));
        return app.Use(async (context, next) =>
        {
            if (CrossSiteRequestGuard.Allows(context.Request))
            {
                await next(context).ConfigureAwait(false);
                return;
            }

            var site = context.Request.Headers[CrossSiteRequestGuard.HeaderName].ToString();
            WebLog.CrossSiteRefused(logger, context.Request.Method, context.Request.Path.ToString(), site);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        });
    }

    /// <summary>
    /// Adds the browser protections to every answer: <paramref name="contentSecurityPolicy"/>, such as
    /// <see cref="SecurityHeaders.SameOriginPolicy"/>, no MIME sniffing or framing, a strict referrer policy, no camera,
    /// microphone, location, payment or USB, and an opener policy of the same origin. They are added as the answer starts,
    /// so an answer the error handling replaces still has them.
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, string contentSecurityPolicy) =>
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.ContentSecurityPolicy = contentSecurityPolicy;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
                headers["Cross-Origin-Opener-Policy"] = "same-origin";
                return Task.CompletedTask;
            });

            return next(context);
        });

    /// <summary>
    /// Answers every error as problem details (<c>application/problem+json</c>, with the request's <c>traceId</c>): an
    /// exception no endpoint caught is logged and answered 500, or a bad request's own status, without its message; and
    /// an answer with an error status and no body, such as a 404 or the cross-site guard's 403, gets one. Goes after the
    /// security headers and before every other step, so it answers their errors too.
    /// </summary>
    public static IApplicationBuilder UseProblemAnswers(this IApplicationBuilder app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        return app;
    }

    /// <summary>
    /// Answers 429, with <c>Retry-After</c>, once a signed-in person, or an address not signed in, has made
    /// <c>RateLimits:PermitsPerMinute</c> requests in a minute (300 unless set), and applies the stricter
    /// <see cref="RateLimits.SignIn"/> to the endpoints that require it. Goes after <c>UseAuthentication</c>, so a person
    /// is counted as themselves wherever they are, and before <c>UseAuthorization</c>.
    /// </summary>
    public static IApplicationBuilder UseRateLimits(this IApplicationBuilder app) => app.UseRateLimiter();

    /// <summary>
    /// Serves the client's built files from <c>wwwroot</c>, compressed when the browser accepts it. A file whose name holds
    /// a content hash may be kept for a year; any other is checked again on each use. Goes before sign-in, which no script
    /// or stylesheet needs, and before an explicit <c>UseRouting</c>: a <c>WebApplication</c> otherwise routes first, and a
    /// request routed to the client's pages is never served a file.
    /// </summary>
    public static IApplicationBuilder UseClientFiles(this IApplicationBuilder app)
    {
        app.UseResponseCompression();
        app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = ClientPages.CacheByName });
        return app;
    }
}
