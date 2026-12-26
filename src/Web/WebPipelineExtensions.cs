using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace Meadowlark.Foundation.Web;

// Static because extension methods must be.

/// <summary>Provides extension methods that add the shared steps of a web API's request pipeline.</summary>
/// <remarks>
/// <see cref="UseWebDefaults(IApplicationBuilder)"/> adds every step in order. The steps are public for a service that
/// needs its own order; a step that needs the services <c>AddWebDefaults</c> registers says so.
/// </remarks>
public static class WebPipelineExtensions
{
    private const string NoStore = "private, no-store";

    /// <summary>Adds every step of the pipeline in order, with the default <see cref="WebPipeline"/>.</summary>
    /// <param name="app">The application builder.</param>
    /// <returns>The <paramref name="app"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException"><c>AddWebDefaults</c> was not called.</exception>
    /// <remarks>
    /// <para>
    /// The steps are <see cref="UseTransportSecurity"/>, <see cref="UseSecurityHeaders(IApplicationBuilder, string)"/> with
    /// <see cref="SecurityHeaders.SameOriginPolicy"/>, <see cref="UseProblemAnswers"/>, <see cref="UseCrossSiteProtection"/>,
    /// <see cref="UseClientFiles"/>, <c>UseRouting</c>, <c>UseCors</c>, <c>UseAuthentication</c> when sign-in is
    /// registered, <see cref="UseRateLimits"/>, <c>UseAuthorization</c> when authorization is registered, and
    /// <c>UseOutputCache</c>. CORS precedes the rate limits, so a listed site can read their 429. The cache follows the rate
    /// limits and authorization, so a cached response is still counted and never served to anyone the endpoint refuses.
    /// </para>
    /// <para>
    /// Call it on the <c>WebApplication</c> before mapping endpoints. Its <c>UseRouting</c> is explicit, so a
    /// <c>WebApplication</c> does not route before every step, which would answer a request for a client file with a page
    /// and skip an endpoint's rate limit.
    /// </para>
    /// </remarks>
    public static IApplicationBuilder UseWebDefaults(this IApplicationBuilder app) => app.UseWebDefaults(new WebPipeline());

    /// <summary>
    /// Adds every step of the pipeline in order, as <see cref="UseWebDefaults(IApplicationBuilder)"/> does, configured by
    /// <paramref name="pipeline"/>.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <param name="pipeline">The pipeline options.</param>
    /// <returns>The <paramref name="app"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException"><c>AddWebDefaults</c> was not called.</exception>
    /// <exception cref="ArgumentException"><see cref="WebPipeline.CompressApi"/> is set without <see cref="WebPipeline.ApiPrefix"/>.</exception>
    /// <remarks>
    /// A response under <see cref="WebPipeline.ApiPrefix"/> with no <c>Cache-Control</c> gets <c>private, no-store</c>. The
    /// client's files are served only if <see cref="WebPipeline.ServesClientFiles"/> is set, and
    /// <see cref="UseApiCompression"/> follows the security headers if <see cref="WebPipeline.CompressApi"/> is set.
    /// </remarks>
    public static IApplicationBuilder UseWebDefaults(this IApplicationBuilder app, WebPipeline pipeline)
    {
        PipelineOrder.RequireWebDefaults(app, nameof(UseWebDefaults));
        app.Properties[ApiEndpointExtensions.PipelineProperty] = pipeline;

        // The same test a WebApplication uses to add these steps itself, so a service without sign-in or authorization
        // does not fail for lacking their services.
        var registered = app.ApplicationServices.GetService<IServiceProviderIsService>();
        var authenticates = registered?.IsService(typeof(IAuthenticationSchemeProvider)) is true;
        var authorizes = registered?.IsService(typeof(IAuthorizationHandlerProvider)) is true;

        app.UseTransportSecurity();
        if (pipeline.ApiPrefix is { } apiPrefix)
        {
            app.UseSecurityHeaders(pipeline.ContentSecurityPolicy, apiPrefix, pipeline.ApiContentSecurityPolicy);
            if (pipeline.CompressApi)
            {
                app.UseApiCompression(apiPrefix);
            }
        }
        else
        {
            if (pipeline.CompressApi)
            {
                throw new ArgumentException("WebPipeline.CompressApi is true, but ApiPrefix is null. Set ApiPrefix to a segment, such as 'api'.", nameof(pipeline));
            }

            app.UseSecurityHeaders(pipeline.ContentSecurityPolicy);
        }

        app.UseProblemAnswers();
        app.UseCrossSiteProtection();
        if (pipeline.ServesClientFiles)
        {
            app.UseClientFiles();
        }

        app.UseRouting();
        app.UseCors();
        if (authenticates)
        {
            app.UseAuthentication();
        }

        app.UseRateLimits();
        if (authorizes)
        {
            app.UseAuthorization();
        }

        app.UseOutputCache();
        return app;
    }

    /// <summary>
    /// Reads the scheme and client address from listed proxies and, outside development, enables HSTS and marks every
    /// cookie Secure.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <returns>The <paramref name="app"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException"><c>AddWebDefaults</c> was not called.</exception>
    /// <remarks>
    /// Outside development, a request whose scheme an unlisted proxy forwarded is answered 400, and the proxy's address is
    /// logged once as an error; in development, it is logged once as a warning and the request continues. A request whose
    /// client address alone an unlisted proxy forwarded is not refused, since a proxy in front of the browser may add it.
    /// Each refusal is counted by <c>meadowlark.web.refusals</c> on the <c>Meadowlark.Foundation.Web</c> meter, tagged
    /// <c>reason</c> <c>unlistedProxy</c>. Add this step first, so every later step sees the request as the browser sent
    /// it.
    /// </remarks>
    public static IApplicationBuilder UseTransportSecurity(this IApplicationBuilder app)
    {
        PipelineOrder.RequireWebDefaults(app, nameof(UseTransportSecurity));

        // When ASP.NET reads the headers itself, as Aspire configures it to on Azure Container Apps, reading them again
        // would take the entry before the one the proxy added, which a client can forge.
        if (!app.ApplicationServices.GetRequiredService<ForwardedHeadersReading>().ByAspNet)
        {
            app.UseForwardedHeaders();
        }

        var unlistedProxies = app.ApplicationServices.GetRequiredService<UnlistedProxyGuard>();
        var metrics = app.ApplicationServices.GetService<WebMetrics>() ?? new WebMetrics();
        app.Use(async (context, next) =>
        {
            if (unlistedProxies.Allows(context))
            {
                await next(context).ConfigureAwait(false);
                return;
            }

            metrics.UnlistedProxyRefused();

            // Written here because UseProblemAnswers comes later in the pipeline.
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.RequestServices.GetRequiredService<IProblemDetailsService>()
                .WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context,
                    ProblemDetails = new ProblemDetails { Status = StatusCodes.Status400BadRequest },
                })
                .ConfigureAwait(false);
        });

        if (!app.ApplicationServices.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            app.UseHsts();
            app.UseCookiePolicy(new CookiePolicyOptions { Secure = CookieSecurePolicy.Always });
        }

        return app;
    }

    /// <summary>
    /// Answers 403 when the browser's <c>Sec-Fetch-Site</c> says an unsafe request (any method but GET, HEAD, OPTIONS, and
    /// TRACE) came from anywhere but the site's own pages.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <returns>The <paramref name="app"/>, for chaining.</returns>
    /// <remarks>
    /// A SameSite cookie is still sent from a sibling subdomain, so this step refuses what SameSite does not. A warning is
    /// logged at most once a minute, with a count of refusals not logged, and each refusal is counted by
    /// <c>meadowlark.web.refusals</c> on the <c>Meadowlark.Foundation.Web</c> meter, tagged <c>reason</c>
    /// <c>crossSite</c>. The warning does not name the request's path, which can hold a secret; the path is in the
    /// <c>RequestPath</c> scope that ASP.NET Core gives each log record, and in the request's trace. Add this step before
    /// routing, so no endpoint, sign-in, or rate limit sees the request.
    /// </remarks>
    public static IApplicationBuilder UseCrossSiteProtection(this IApplicationBuilder app)
    {
        PipelineOrder.Take(app);
        var refusals = new CrossSiteRefusalLog(
            app.ApplicationServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(CrossSiteRequestGuard)),
            app.ApplicationServices.GetService<TimeProvider>() ?? TimeProvider.System);
        var metrics = app.ApplicationServices.GetService<WebMetrics>() ?? new WebMetrics();
        return app.Use(async (context, next) =>
        {
            if (CrossSiteRequestGuard.Allows(context.Request))
            {
                await next(context).ConfigureAwait(false);
                return;
            }

            var site = context.Request.Headers[CrossSiteRequestGuard.HeaderName].ToString();
            refusals.Refused(context.Request.Method, site);
            metrics.CrossSiteRefused();
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        });
    }

    /// <summary>Adds browser security headers to every response.</summary>
    /// <param name="app">The application builder.</param>
    /// <param name="contentSecurityPolicy">The content security policy, such as <see cref="SecurityHeaders.SameOriginPolicy"/>.</param>
    /// <returns>The <paramref name="app"/>, for chaining.</returns>
    /// <remarks>
    /// Besides the content security policy, the headers forbid MIME sniffing and framing, set a strict referrer policy, deny
    /// camera, microphone, location, payment, and USB, and set a same-origin opener policy. They are added when the response
    /// starts, so a response that error handling replaces still has them. An endpoint that sets one of these headers keeps
    /// its own value.
    /// </remarks>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, string contentSecurityPolicy) =>
        app.UseSecurityHeaders(_ => contentSecurityPolicy, api: null);

    /// <summary>
    /// Adds browser security headers to every response, as <see cref="UseSecurityHeaders(IApplicationBuilder, string)"/>
    /// does, with a separate content security policy for API responses.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <param name="contentSecurityPolicy">
    /// The content security policy outside the API, such as <see cref="SecurityHeaders.StaticSitePolicy"/>.
    /// </param>
    /// <param name="apiPrefix">The first segment of the API's routes, such as <c>api</c>.</param>
    /// <param name="apiContentSecurityPolicy">
    /// The content security policy under <paramref name="apiPrefix"/>, such as <see cref="SecurityHeaders.ApiPolicy"/>.
    /// </param>
    /// <returns>The <paramref name="app"/>, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="apiPrefix"/> is empty or <c>/</c>.</exception>
    /// <remarks>
    /// A response under <paramref name="apiPrefix"/> with no <c>Cache-Control</c> gets <c>private, no-store</c>, so neither
    /// the browser nor a proxy keeps a person's data. An endpoint that may be cached uses <c>CacheAnswers</c> or sets
    /// <c>Cache-Control</c> itself.
    /// </remarks>
    public static IApplicationBuilder UseSecurityHeaders(
        this IApplicationBuilder app, string contentSecurityPolicy, string apiPrefix, string apiContentSecurityPolicy)
    {
        var api = ApiPath(apiPrefix);
        return app.UseSecurityHeaders(
            request => request.Path.StartsWithSegments(api, StringComparison.OrdinalIgnoreCase) ? apiContentSecurityPolicy : contentSecurityPolicy,
            api);
    }

    /// <summary>
    /// Compresses JSON and problem responses under <paramref name="apiPrefix"/> with Brotli or gzip at the fastest level,
    /// over HTTPS too.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <param name="apiPrefix">The first segment of the API's routes, such as <c>api</c>.</param>
    /// <returns>The <paramref name="app"/>, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="apiPrefix"/> is empty or <c>/</c>.</exception>
    /// <exception cref="InvalidOperationException">An explicit <c>UseRouting</c> precedes this step.</exception>
    /// <remarks>
    /// <para>
    /// Use it only for an API in which no response holds a secret, such as a token, beside data from the request (BREACH).
    /// An endpoint whose response must not be compressed sets <c>IHttpsCompressionFeature.Mode</c> to
    /// <c>DoNotCompress</c> before it writes.
    /// </para>
    /// <para>
    /// Add this step after <see cref="UseTransportSecurity"/>, so it sees the browser's scheme; before
    /// <see cref="UseProblemAnswers"/>, so problems are compressed too; and before <c>UseRouting</c> and
    /// <c>UseOutputCache</c>, so a response is cached uncompressed and compressed for each request. The client's files keep
    /// their own compression.
    /// </para>
    /// </remarks>
    public static IApplicationBuilder UseApiCompression(this IApplicationBuilder app, string apiPrefix)
    {
        var api = ApiPath(apiPrefix);
        PipelineOrder.Take(app);
        PipelineOrder.CheckApiCompression(app);
        var compression = ApiCompression.Provider(app.ApplicationServices);
        return app.UseWhen(
            context => context.Request.Path.StartsWithSegments(api, StringComparison.OrdinalIgnoreCase),
            answers => answers.UseMiddleware<ResponseCompressionMiddleware>(compression));
    }

    private static PathString ApiPath(string apiPrefix)
    {
        var api = new PathString($"/{apiPrefix.Trim('/')}");
        if (api == "/")
        {
            throw new ArgumentException($"The API prefix '{apiPrefix}' does not name a segment. Use a segment, such as 'api'.", nameof(apiPrefix));
        }

        return api;
    }

    private static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, Func<HttpRequest, string> contentSecurityPolicy, PathString? api)
    {
        PipelineOrder.Take(app);
        return app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;

                // Set as the response starts: after the endpoint and CacheAnswers, which may set their own value, and after
                // the output cache has copied the headers, so the cached copy does not hold this one.
                if (api is { } apiPath
                    && context.Request.Path.StartsWithSegments(apiPath, StringComparison.OrdinalIgnoreCase)
                    && headers.CacheControl.Count == 0)
                {
                    headers.CacheControl = NoStore;
                }

                // TryAdd keeps a value the endpoint set, such as a feed's Referrer-Policy: no-referrer.
                headers.TryAdd(HeaderNames.ContentSecurityPolicy, contentSecurityPolicy(context.Request));
                headers.TryAdd(HeaderNames.XContentTypeOptions, "nosniff");
                headers.TryAdd(HeaderNames.XFrameOptions, "DENY");
                headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
                headers.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=(), payment=(), usb=()");
                headers.TryAdd("Cross-Origin-Opener-Policy", "same-origin");
                return Task.CompletedTask;
            });

            return next(context);
        });
    }

    /// <summary>
    /// Writes every error response as problem details (<c>application/problem+json</c>, with the request's <c>traceId</c>).
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <returns>The <paramref name="app"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException"><c>AddWebDefaults</c> was not called.</exception>
    /// <remarks>
    /// An uncaught exception is logged and answered 500, or with a bad request's own status, without its message. An error
    /// status with no body, such as a 404, the cross-site guard's 403, or a status set by an <c>IExceptionHandler</c>, gets
    /// one. Each field of a validation problem is renamed to its JSON path, so a C# path such as <c>Items[0].Name</c>
    /// becomes <c>items[0].name</c>. Add this step after the security headers and before every other step, so it handles
    /// their errors too.
    /// </remarks>
    public static IApplicationBuilder UseProblemAnswers(this IApplicationBuilder app)
    {
        PipelineOrder.RequireWebDefaults(app, nameof(UseProblemAnswers));

        // Added before the exception handler, so it also sees the response an IExceptionHandler gave.
        app.UseStatusCodePages();
        app.UseExceptionHandler();
        return app;
    }

    /// <summary>
    /// Applies the rate limits in <see cref="RateLimitSettings"/> to each person or address, and the stricter
    /// <see cref="RateLimits.SignIn"/> and <see cref="RateLimits.Costly"/> to the endpoints that require them.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <returns>The <paramref name="app"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// <c>AddWebDefaults</c> was not called, or the step is out of order; the order is checked when the app is built.
    /// </exception>
    /// <remarks>
    /// A request over a limit is answered 429 with <c>Retry-After</c> and a problem. Add this step after an explicit
    /// <c>UseRouting</c>, so endpoint policies apply; after <c>UseAuthentication</c>, so a person is counted as themselves;
    /// and before <c>UseAuthorization</c>, so refused requests are counted too.
    /// </remarks>
    public static IApplicationBuilder UseRateLimits(this IApplicationBuilder app)
    {
        PipelineOrder.RequireWebDefaults(app, nameof(UseRateLimits));
        PipelineOrder.CheckRateLimits(app);
        return app.UseRateLimiter();
    }

    /// <summary>
    /// Serves the client's built files from <c>wwwroot</c>, compressed when the browser accepts it.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <returns>The <paramref name="app"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// <c>AddWebDefaults</c> was not called, or no explicit <c>UseRouting</c> follows; the order is checked when the app
    /// is built.
    /// </exception>
    /// <remarks>
    /// <para>
    /// A file named by its content hash may be cached for a year; any other is revalidated on each use. Each address may
    /// fetch <c>RateLimits:FilePermitsPerMinute</c> files per minute. This step does not compress API responses.
    /// </para>
    /// <para>
    /// Add this step before sign-in, which no file needs, and before an explicit <c>UseRouting</c>; otherwise a
    /// <c>WebApplication</c> routes first and a request routed to the client's pages is never served a file.
    /// </para>
    /// <para>
    /// <c>WithClient</c> in <c>Meadowlark.Foundation.AppHost</c> puts the client's build in <c>wwwroot</c> when published.
    /// </para>
    /// </remarks>
    public static IApplicationBuilder UseClientFiles(this IApplicationBuilder app)
    {
        PipelineOrder.RequireWebDefaults(app, nameof(UseClientFiles));
        PipelineOrder.CheckClientFiles(app);
        var files = app.ApplicationServices.GetRequiredService<IWebHostEnvironment>().WebRootFileProvider;
        var limiter = app.ApplicationServices.GetRequiredService<RateLimitSettings>().FileLimiter();

        // Only files served from wwwroot are counted and compressed here. Everything else, including API responses,
        // continues to the other limits uncompressed, so a secret is never compressed beside data from the request
        // (BREACH). MapClientPages compresses the pages it serves, which are files from wwwroot too.
        app.UseWhen(
            context => (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
                && files.GetFileInfo(context.Request.Path.Value ?? string.Empty) is { Exists: true, IsDirectory: false },
            file =>
            {
                file.Use(async (context, next) =>
                {
                    using var lease = await limiter.AcquireAsync(context, cancellationToken: context.RequestAborted).ConfigureAwait(false);
                    if (lease.IsAcquired)
                    {
                        await next(context).ConfigureAwait(false);
                        return;
                    }

                    await TooManyRequests.AnswerAsync(context, lease).ConfigureAwait(false);
                });
                file.UseResponseCompression();
            });
        app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = ClientPages.CacheByName });
        return app;
    }
}
