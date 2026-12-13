using System.Diagnostics.Metrics;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Platform;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ControllerJsonOptions = Microsoft.AspNetCore.Mvc.JsonOptions;

namespace Meadowlark.Foundation.Web.DependencyInjection;

/// <summary>Registers what the steps in <see cref="WebPipelineExtensions"/> need.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class WebHostApplicationBuilderExtensions
{
    private const string KestrelLimitsSection = "Kestrel:Limits";

    private const string MaxRequestBodySizeSetting = "MaxRequestBodySize";

    /// <summary>
    /// Binds the trusted proxies from the <c>ForwardedHeaders</c> section (<c>KnownProxies</c>, <c>KnownNetworks</c>,
    /// <c>ForwardLimit</c> and <c>TrustAnyProxy</c>) and whether HSTS covers subdomains from <c>Hsts:IncludeSubDomains</c>, and registers
    /// compression for the client's files, the problem details <c>UseProblemAnswers</c> writes, the rate limits
    /// <c>UseRateLimits</c> applies, from the <c>RateLimits</c> section, the other sites <c>AllowCrossOrigin</c> lets read
    /// an answer, from <c>Cors:AllowedOrigins</c>, and the cache <c>CacheAnswers</c> keeps answers in, from
    /// <c>OutputCache:SizeLimitMegabytes</c>. A request body that leaves out a parameter of
    /// the constructor it is read through is refused rather than filled with defaults. A
    /// <see cref="ServiceUnavailableException"/> no endpoint catches is answered 503. Kestrel sends no <c>Server</c>
    /// header and reads no request body larger than <see cref="WebDefaults.MaxRequestBodyBytes"/>, from
    /// <c>Kestrel:Limits:MaxRequestBodySize</c>, a megabyte unless set. Outside Development the app refuses to start, with
    /// an <see cref="OptionsValidationException"/> naming <c>AllowedHosts</c>, when that setting is <c>*</c> or not set,
    /// except in the build that writes the API's OpenAPI document, which answers no request. In every environment but
    /// that build's it refuses to start, with an <see cref="InvalidOperationException"/>, when the app took none of the
    /// steps in <see cref="WebPipelineExtensions"/>, as <c>UseWebDefaults</c> takes them all.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// A listed proxy is not an address or a network, the forward limit, a rate limit or the cache's size is below 1, an
    /// allowed origin is not one a browser sends, ASP.NET reads the
    /// forwarded headers itself with no proxy listed and <c>TrustAnyProxy</c> not set, the request body limit is below 1,
    /// or one of those sections holds a key the package does not read, which would change nothing.
    /// </exception>
    public static IHostApplicationBuilder AddWebDefaults(this IHostApplicationBuilder builder) => builder.AddWebDefaults(web => web);

    /// <summary>
    /// Registers what <see cref="AddWebDefaults(IHostApplicationBuilder)"/> does, with the settings
    /// <paramref name="configure"/> returns from those bound from configuration, such as
    /// <c>web =&gt; web with { RateLimits = web.RateLimits with { PermitsPerMinute = 600 } }</c>. A value it sets wins over
    /// configuration; one it leaves keeps what configuration says.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The settings <paramref name="configure"/> returns are invalid, such as a type in
    /// <see cref="WebDefaults.ServiceUnavailableExceptions"/> that is not an exception, or a section holds a key the package does not read,
    /// as for <see cref="AddWebDefaults(IHostApplicationBuilder)"/>, except that the <c>RateLimits</c> section may hold
    /// the settings of <see cref="WebDefaults.OwnRateLimitSettings"/> too when <see cref="WebDefaults.OwnRateLimits"/> is set,
    /// and any key when <see cref="WebDefaults.OwnRateLimitSettings"/> is null; the message names each setting by its configuration key.
    /// Or the web defaults are already registered.
    /// </exception>
    public static IHostApplicationBuilder AddWebDefaults(this IHostApplicationBuilder builder, Func<WebDefaults, WebDefaults> configure)
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(RateLimitSettings)))
        {
            throw new InvalidOperationException("AddWebDefaults was called twice; call it once, with every setting.");
        }

        var configured = new WebDefaults
        {
            ForwardedHeaders = builder.Configuration.GetSection(ForwardedHeadersSettings.SectionName).Get<ForwardedHeadersSettings>()
                ?? new ForwardedHeadersSettings(),
            Hsts = builder.Configuration.GetSection(HstsSettings.SectionName).Get<HstsSettings>() ?? new HstsSettings(),
            CrossOrigin = builder.Configuration.GetSection(CrossOriginSettings.SectionName).Get<CrossOriginSettings>() ?? new CrossOriginSettings(),
            OutputCache = builder.Configuration.GetSection(AnswerCacheSettings.SectionName).Get<AnswerCacheSettings>() ?? new AnswerCacheSettings(),
            RateLimits = builder.Configuration.GetSection(RateLimitSettings.SectionName).Get<RateLimitSettings>() ?? new RateLimitSettings(),
            MaxRequestBodyBytes = builder.Configuration.GetValue<long?>($"{KestrelLimitsSection}:{MaxRequestBodySizeSetting}") ?? WebDefaults.DefaultMaxRequestBodyBytes,
        };
        var web = configure(configured);
        var forwarded = web.ForwardedHeaders;
        var reading = new ForwardedHeadersReading(
            string.Equals(builder.Configuration[ForwardedHeadersSettings.AspNetReadsHeaders], "true", StringComparison.OrdinalIgnoreCase));
        var forwardedCheck = Checked(builder.Configuration, ForwardedHeadersSettings.SectionName, forwarded);
        forwarded.CheckReading(forwardedCheck, reading.ByAspNet);

        // A service with limits of its own may keep their settings in the same section, named by OwnRateLimitSettings;
        // with none named, the section may hold anything.
        Type[] rateLimitReaders = web.OwnRateLimits is null ? [typeof(RateLimitSettings)]
            : web.OwnRateLimitSettings is { } own ? [typeof(RateLimitSettings), own]
            : [];
        var rateLimitCheck = new SettingsCheck(RateLimitSettings.SectionName);
        if (rateLimitReaders.Length > 0)
        {
            rateLimitCheck.RejectUnknownKeys(builder.Configuration, rateLimitReaders);
        }

        SettingsCheck.ThrowIfAny(
            forwardedCheck,
            Checked(builder.Configuration, HstsSettings.SectionName, web.Hsts),
            Checked(builder.Configuration, CrossOriginSettings.SectionName, web.CrossOrigin),
            Checked(builder.Configuration, AnswerCacheSettings.SectionName, web.OutputCache),
            rateLimitCheck.Validate(web.RateLimits),
            new SettingsCheck(KestrelLimitsSection).Require(
                web.MaxRequestBodyBytes >= 1, MaxRequestBodySizeSetting, $"at least 1 byte; it is {web.MaxRequestBodyBytes}"));

        builder.Services.Configure<ForwardedHeadersOptions>(forwarded.ApplyTo);
        builder.Services.AddSingleton(reading);
        builder.Services.TryAddSingleton<WebMetrics>();
        builder.Services.AddSingleton(services => new UnlistedProxyGuard(
            services.GetRequiredService<ILogger<UnlistedProxyGuard>>(),
            refuses: !services.GetRequiredService<IHostEnvironment>().IsDevelopment()));

        builder.Services.Configure<HstsOptions>(web.Hsts.ApplyTo);

        // After ASP.NET binds the Kestrel section, so the limit is never unlimited and no answer says what serves it.
        builder.Services.Configure<KestrelServerOptions>(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = web.MaxRequestBodyBytes;
        });

        // The build that writes the OpenAPI document starts the host as Production, but answers no request.
        if (!ApiDocumentBuild.IsRunning)
        {
            builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<HostFilteringOptions>, AllowedHostsValidation>());
            builder.Services.AddOptions<HostFilteringOptions>().ValidateOnStart();
            builder.Services.AddSingleton<PipelineSteps>();
            builder.Services.AddTransient<IStartupFilter, PipelineRequired>();
        }

        var rateLimits = web.RateLimits;
        builder.Services.AddRateLimiter(options =>
        {
            rateLimits.ApplyTo(options);
            web.OwnRateLimits?.Invoke(options);
        });
        builder.Services.AddSingleton(rateLimits);

        var crossOrigin = web.CrossOrigin;
        builder.Services.AddSingleton(crossOrigin);
        builder.Services.AddCors(crossOrigin.ApplyTo);

        var outputCache = web.OutputCache;
        builder.Services.AddOutputCache(outputCache.ApplyTo);

        builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemShape.Apply);
        var unavailable = web.ServiceUnavailableExceptions;
        if (unavailable.FirstOrDefault(type => !typeof(Exception).IsAssignableFrom(type)) is { } notAnException)
        {
            throw new InvalidOperationException(
                $"{nameof(WebDefaults)}.{nameof(WebDefaults.ServiceUnavailableExceptions)} lists exception types; {notAnException.FullName} is not one.");
        }

        builder.Services.Configure<ServiceUnavailableOptions>(options => options.ExceptionTypes = [.. options.ExceptionTypes, .. unavailable]);
        ServiceUnavailableHandler.AddTo(builder.Services);

        // Numbers read only from numbers matter here beyond reading: the web defaults also read them from strings, and so
        // type each in the API's document, and the client, as number or string.
        // Controllers have options of their own, while the document is made from the minimal endpoints', so both are set.
        builder.Services.ConfigureHttpJsonOptions(options => JsonDefaults.Apply(options.SerializerOptions, web.EnumNaming));
        builder.Services.Configure<ControllerJsonOptions>(options => JsonDefaults.Apply(options.JsonSerializerOptions, web.EnumNaming));

        // Over HTTPS too, which ASP.NET leaves off because of BREACH: UseClientFiles compresses only the client's own
        // files, which hold nothing about anyone, so it cannot apply.
        builder.Services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.MimeTypes = web.CompressedFileTypes;
        });
        return builder;
    }

    private static SettingsCheck Checked(IConfiguration configuration, string section, object settings) =>
        new SettingsCheck(section).RejectUnknownKeys(configuration, settings.GetType()).Validate(settings);
}
