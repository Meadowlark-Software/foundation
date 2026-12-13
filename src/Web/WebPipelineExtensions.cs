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

/// <summary>
/// The steps of a web API's request pipeline that every service shares. Each needs the services
/// <c>AddWebDefaults</c> registers. <see cref="UseWebDefaults(IApplicationBuilder)"/> takes them all in order and is
/// what a service calls; the steps are public for a service that needs a pipeline of its own order.
/// </summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class WebPipelineExtensions
{
    private const string NoStore = "private, no-store";

    /// <summary>
    /// Takes every step in the order they need: <see cref="UseTransportSecurity"/>, <see cref="UseSecurityHeaders(IApplicationBuilder, string)"/> with
    /// <see cref="SecurityHeaders.SameOriginPolicy"/>, <see cref="UseProblemAnswers"/>, <see cref="UseCrossSiteProtection"/>,
    /// <see cref="UseClientFiles"/>, <c>UseRouting</c>, <c>UseCors</c>, <c>UseAuthentication</c> when sign-in is
    /// registered, <see cref="UseRateLimits"/>, <c>UseAuthorization</c> when authorization is registered, and
    /// <c>UseOutputCache</c>. CORS goes before the rate limits, so a listed site can read their 429, and the cache after
    /// them and authorization, so a kept answer is still counted, and never given to anyone the endpoint refuses. Call it on the
    /// <c>WebApplication</c>, before mapping its endpoints, which then run after every step.
    /// </summary>
    /// <remarks>
    /// Its <c>UseRouting</c> is explicit, so a <c>WebApplication</c> does not route ahead of every step, which would answer
    /// a request for the client's files with its pages and skip an endpoint's own rate limit.
    /// </remarks>
    /// <exception cref="InvalidOperationException"><c>AddWebDefaults</c> was not called.</exception>
    public static IApplicationBuilder UseWebDefaults(this IApplicationBuilder app) => app.UseWebDefaults(new WebPipeline());

    /// <summary>
    /// Takes every step as <see cref="UseWebDefaults(IApplicationBuilder)"/> does, with the content security policies
    /// <paramref name="pipeline"/> gives, <c>Cache-Control: private, no-store</c> on an answer under
    /// <see cref="WebPipeline.ApiPrefix"/> that says nothing of caching, the client's files only if it serves them, and, if it asks,
    /// <see cref="UseApiCompression"/> after the security headers.
    /// </summary>
    /// <exception cref="InvalidOperationException"><c>AddWebDefaults</c> was not called.</exception>
    /// <exception cref="ArgumentException"><see cref="WebPipeline.CompressApi"/> is set without <see cref="WebPipeline.ApiPrefix"/>.</exception>
    public static IApplicationBuilder UseWebDefaults(this IApplicationBuilder app, WebPipeline pipeline)
    {
        PipelineOrder.RequireWebDefaults(app, nameof(UseWebDefaults));
        app.Properties[ApiEndpointExtensions.PipelineProperty] = pipeline;

        // The same test a WebApplication uses to add them by itself, so a service without sign-in, or without
        // authorization, is not refused for lacking their services.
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
                throw new ArgumentException("WebPipeline.CompressApi compresses the answers under ApiPrefix; set ApiPrefix too, such as \"api\".", nameof(pipeline));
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
    /// Takes the scheme and client address from listed proxies, and outside development tells browsers to use HTTPS only and
    /// marks every cookie Secure. A request whose scheme an unlisted proxy forwarded is answered 400 outside development,
    /// and its address logged once as an error; in development the address is logged once as a warning and the request goes
    /// on. Goes first, so every later step sees the request as the browser sent it.
    /// </summary>
    /// <exception cref="InvalidOperationException"><c>AddWebDefaults</c> was not called.</exception>
    public static IApplicationBuilder UseTransportSecurity(this IApplicationBuilder app)
    {
        PipelineOrder.RequireWebDefaults(app, nameof(UseTransportSecurity));

        // When ASP.NET reads the headers itself, as Aspire has it do on Azure Container Apps, reading them again would take
        // an entry a browser wrote after the one the proxy added.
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

            // written here, as the problem answers come later in the pipeline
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
    /// Answers 403 when a browser says a request that changes something (any method but GET, HEAD, OPTIONS and TRACE) came
    /// from anywhere but the site's own pages, and logs a warning at most once a minute, counting those it did not log. Goes
    /// before routing, so no endpoint, sign-in or rate limit sees it.
    /// </summary>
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
            refusals.Refused(context.Request.Method, context.Request.Path.ToString(), site);
            metrics.CrossSiteRefused();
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
        app.UseSecurityHeaders(_ => contentSecurityPolicy, api: null);

    /// <summary>
    /// Adds the browser protections to every answer as <see cref="UseSecurityHeaders(IApplicationBuilder, string)"/> does,
    /// with <paramref name="apiContentSecurityPolicy"/>, such as <see cref="SecurityHeaders.ApiPolicy"/>, on an answer under
    /// <paramref name="apiPrefix"/>, and <paramref name="contentSecurityPolicy"/>, such as
    /// <see cref="SecurityHeaders.StaticSitePolicy"/>, on every other: the site's pages and files, and a 404 for any path
    /// outside the API. An answer under <paramref name="apiPrefix"/> that says nothing of caching gets
    /// <c>Cache-Control: private, no-store</c>, so neither the browser nor anything between keeps a person's data; an
    /// endpoint that may be kept says so with <c>CacheAnswers</c>, or sets <c>Cache-Control</c> itself.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="apiPrefix"/> is empty, so every answer would be the API's.</exception>
    public static IApplicationBuilder UseSecurityHeaders(
        this IApplicationBuilder app, string contentSecurityPolicy, string apiPrefix, string apiContentSecurityPolicy)
    {
        var api = ApiPath(apiPrefix);
        return app.UseSecurityHeaders(
            request => request.Path.StartsWithSegments(api, StringComparison.OrdinalIgnoreCase) ? apiContentSecurityPolicy : contentSecurityPolicy,
            api);
    }

    /// <summary>
    /// Compresses the answers under <paramref name="apiPrefix"/>, such as <c>api</c>, that are JSON or problems, with
    /// Brotli or gzip at the fastest level, for a browser that accepts either, over HTTPS too; the client's files keep
    /// their own compression. Goes after <see cref="UseTransportSecurity"/>, so it sees the scheme the browser used, and
    /// before <see cref="UseProblemAnswers"/>, so an error's problem is compressed too, and before <c>UseOutputCache</c>,
    /// so a kept answer is kept whole and compressed for each request as it accepts. Use it only for an API none of whose
    /// answers holds a secret, such as a token, beside what a request put in the same answer (BREACH). An endpoint whose
    /// answer must not be compressed sets <c>IHttpsCompressionFeature.Mode</c> to <c>DoNotCompress</c> before it writes.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="apiPrefix"/> is empty, so every answer would be the API's.</exception>
    /// <exception cref="InvalidOperationException">An explicit <c>UseRouting</c> came before it, so it could be inside the output cache.</exception>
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
            throw new ArgumentException($"The API's prefix must name a segment, such as \"api\", not \"{apiPrefix}\", which would take every answer.", nameof(apiPrefix));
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

                // As the answer starts, after the endpoint and CacheAnswers had their say, and after the output cache
                // copied the answer to keep, which a 200 it keeps carries its own public Cache-Control into.
                if (api is { } apiPath
                    && context.Request.Path.StartsWithSegments(apiPath, StringComparison.OrdinalIgnoreCase)
                    && headers.CacheControl.Count == 0)
                {
                    headers.CacheControl = NoStore;
                }

                // An endpoint that set one of these, such as a feed's Referrer-Policy: no-referrer, keeps its own.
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
    /// Answers every error as problem details (<c>application/problem+json</c>, with the request's <c>traceId</c>): an
    /// exception no endpoint caught is logged and answered 500, or a bad request's own status, without its message; and
    /// an answer with an error status and no body, such as a 404, the cross-site guard's 403 or a status a service's own
    /// <c>IExceptionHandler</c> set, gets one. Goes after the security headers and before every other step, so it answers
    /// their errors too.
    /// </summary>
    /// <exception cref="InvalidOperationException"><c>AddWebDefaults</c> was not called.</exception>
    public static IApplicationBuilder UseProblemAnswers(this IApplicationBuilder app)
    {
        PipelineOrder.RequireWebDefaults(app, nameof(UseProblemAnswers));

        // outside the exception handler, so it also sees the answer an exception handler gave
        app.UseStatusCodePages();
        app.UseExceptionHandler();
        return app;
    }

    /// <summary>
    /// Answers 429, with <c>Retry-After</c> and a problem saying the same, once a signed-in person, or an address not signed
    /// in, has made <c>RateLimits:PermitsPerMinute</c> requests in a minute (300 unless set), or has
    /// <c>RateLimits:RequestsAtOnce</c> under way (8 unless set) and <c>RateLimits:RequestsWaiting</c> more waiting for a
    /// place (32 unless set); and applies the stricter <see cref="RateLimits.SignIn"/> and <see cref="RateLimits.Costly"/>
    /// to the endpoints that require them. Goes after an explicit <c>UseRouting</c>, so an endpoint's own limit applies,
    /// after <c>UseAuthentication</c>, so a person is counted as themselves wherever they are, and before
    /// <c>UseAuthorization</c>, so a request it refuses is counted too.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <c>AddWebDefaults</c> was not called, or the step is out of that order; the order is checked as the app is built.
    /// </exception>
    public static IApplicationBuilder UseRateLimits(this IApplicationBuilder app)
    {
        PipelineOrder.RequireWebDefaults(app, nameof(UseRateLimits));
        PipelineOrder.CheckRateLimits(app);
        return app.UseRateLimiter();
    }

    /// <summary>
    /// Serves the client's built files from <c>wwwroot</c>, compressed when the browser accepts it; nothing else is
    /// compressed but the pages <c>MapClientPages</c> answers with, which are such files. A file whose name holds
    /// a content hash may be kept for a year; any other is checked again on each use. Each address may fetch
    /// <c>RateLimits:FilePermitsPerMinute</c> files a minute (300 unless set), as each is sent, and compressed, at the
    /// service's cost. Goes before sign-in, which no script or stylesheet needs, and before an explicit <c>UseRouting</c>:
    /// a <c>WebApplication</c> otherwise routes first, and a request routed to the client's pages is never served a file.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <c>AddWebDefaults</c> was not called, or no explicit <c>UseRouting</c> follows; the order is checked as the app is
    /// built.
    /// </exception>
    public static IApplicationBuilder UseClientFiles(this IApplicationBuilder app)
    {
        PipelineOrder.RequireWebDefaults(app, nameof(UseClientFiles));
        PipelineOrder.CheckClientFiles(app);
        var files = app.ApplicationServices.GetRequiredService<IWebHostEnvironment>().WebRootFileProvider;
        var limiter = app.ApplicationServices.GetRequiredService<RateLimitSettings>().FileLimiter();

        // Only what is served from wwwroot is counted and compressed here. Anything else, the API's answers included,
        // goes on to the other limits uncompressed, so a secret is never compressed beside what a request put in the same
        // answer (BREACH); MapClientPages compresses the pages it answers with, which are files from wwwroot too.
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
