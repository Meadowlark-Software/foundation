using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ControllerJsonOptions = Microsoft.AspNetCore.Mvc.JsonOptions;

namespace Meadowlark.Foundation.Web.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register the services the steps in <see cref="WebPipelineExtensions"/> need.</summary>
public static class WebHostApplicationBuilderExtensions
{
    private const string KestrelLimitsSection = "Kestrel:Limits";

    private const string MaxRequestBodySizeSetting = "MaxRequestBodySize";

    /// <summary>
    /// Registers the services that the steps in <see cref="WebPipelineExtensions"/> need, with <see cref="WebDefaults"/>
    /// bound from configuration.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// A listed proxy is not an address or network; the forward limit, a rate limit, the cache size, or the request body
    /// limit is below 1; an allowed origin is not one a browser sends; ASP.NET reads the forwarded headers itself with no
    /// proxy listed and <c>TrustAnyProxy</c> not set; or a section holds a key the package does not read.
    /// </exception>
    /// <remarks>
    /// <para>
    /// It reads the <c>ForwardedHeaders</c>, <c>Hsts</c>, <c>RateLimits</c>, <c>Cors</c>, and <c>OutputCache</c> sections
    /// and <c>Kestrel:Limits:MaxRequestBodySize</c>, and registers compression for the client's files, problem details, rate
    /// limits, CORS, and the output cache. An uncaught <see cref="ServiceUnavailableException"/> is answered 503. Kestrel
    /// sends no <c>Server</c> header.
    /// </para>
    /// <para>
    /// A request body that omits a constructor parameter is answered 400 rather than filled with its type's default; a
    /// property that may be omitted has a default value or is an <c>init</c> property. A JSON number is read only from a
    /// number, not a string, and enums are written and read by name, as <see cref="WebDefaults.EnumNaming"/> says. These
    /// rules apply to minimal endpoints and controllers, not to JSON the service writes elsewhere, such as to a message bus.
    /// </para>
    /// <para>
    /// Outside Development, the app fails to start with an <see cref="OptionsValidationException"/> naming
    /// <c>AllowedHosts</c> when that setting is <c>*</c>, <c>0.0.0.0</c>, or <c>[::]</c>, or is not set. A request for a
    /// host it does not list is answered 400. The app also fails to start with an
    /// <see cref="InvalidOperationException"/> when it used none of the steps in <see cref="WebPipelineExtensions"/>.
    /// Neither check runs in the build that writes the OpenAPI document.
    /// </para>
    /// </remarks>
    public static IHostApplicationBuilder AddWebDefaults(this IHostApplicationBuilder builder) => builder.AddWebDefaults(web => web);

    /// <summary>
    /// Registers the services as <see cref="AddWebDefaults(IHostApplicationBuilder)"/> does, with settings changed in code.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <param name="configure">
    /// A function that returns the settings to use from those bound from configuration, such as
    /// <c>web =&gt; web with { RateLimits = web.RateLimits with { PermitsPerMinute = 600 } }</c>. A value it sets overrides
    /// configuration.
    /// </param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// The web defaults are already registered, or the settings are invalid as for
    /// <see cref="AddWebDefaults(IHostApplicationBuilder)"/>, or a type in
    /// <see cref="WebDefaults.ServiceUnavailableExceptions"/> is not an exception. The message names each setting by its
    /// configuration key.
    /// </exception>
    /// <remarks>
    /// When <see cref="WebDefaults.OwnRateLimits"/> is set, the <c>RateLimits</c> section may also hold the settings of
    /// <see cref="WebDefaults.OwnRateLimitSettings"/>, or any key if that is <see langword="null"/>.
    /// </remarks>
    public static IHostApplicationBuilder AddWebDefaults(this IHostApplicationBuilder builder, Func<WebDefaults, WebDefaults> configure)
    {
        if (builder.Services.Any(descriptor => descriptor.ServiceType == typeof(RateLimitSettings)))
        {
            throw new InvalidOperationException("AddWebDefaults was called twice. Call it once, with every setting.");
        }

        var configured = new WebDefaults
        {
            ForwardedHeaders = PlainSettings.Bind<ForwardedHeadersSettings>(builder.Configuration, ForwardedHeadersSettings.SectionName),
            Hsts = PlainSettings.Bind<HstsSettings>(builder.Configuration, HstsSettings.SectionName),
            CrossOrigin = PlainSettings.Bind<CrossOriginSettings>(builder.Configuration, CrossOriginSettings.SectionName),
            OutputCache = PlainSettings.Bind<AnswerCacheSettings>(builder.Configuration, AnswerCacheSettings.SectionName),
            RateLimits = PlainSettings.Bind<RateLimitSettings>(builder.Configuration, RateLimitSettings.SectionName),
            MaxRequestBodyBytes = MaxRequestBodySizeOf(builder.Configuration) ?? WebDefaults.DefaultMaxRequestBodyBytes,
        };
        var web = configure(configured);
        var forwarded = web.ForwardedHeaders;
        var reading = new ForwardedHeadersReading(
            string.Equals(builder.Configuration[ForwardedHeadersSettings.AspNetReadsHeaders], "true", StringComparison.OrdinalIgnoreCase));
        var forwardedCheck = Checked(builder.Configuration, ForwardedHeadersSettings.SectionName, forwarded);
        forwarded.CheckReading(forwardedCheck, reading.ByAspNet);

        SettingsCheck.ThrowIfAny(
            forwardedCheck,
            Checked(builder.Configuration, HstsSettings.SectionName, web.Hsts),
            Checked(builder.Configuration, CrossOriginSettings.SectionName, web.CrossOrigin),
            Checked(builder.Configuration, AnswerCacheSettings.SectionName, web.OutputCache),
            CheckedRateLimits(builder.Configuration, web),
            new SettingsCheck(KestrelLimitsSection).Require(
                web.MaxRequestBodyBytes >= 1, MaxRequestBodySizeSetting, $"at least 1 byte; it is {web.MaxRequestBodyBytes}"));

        builder.Services.Configure<ForwardedHeadersOptions>(forwarded.ApplyTo);
        builder.Services.AddSingleton(reading);
        builder.Services.TryAddSingleton<WebMetrics>();
        builder.Services.AddSingleton(services => new UnlistedProxyGuard(
            services.GetRequiredService<ILogger<UnlistedProxyGuard>>(),
            refuses: !services.GetRequiredService<IHostEnvironment>().IsDevelopment()));

        builder.Services.Configure<HstsOptions>(web.Hsts.ApplyTo);

        // Runs after ASP.NET binds the Kestrel section, so configuration cannot remove the limit or add the Server header.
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
        builder.Services.AddSingleton<ISignInLimit, AddressSignInLimit>();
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
                $"{nameof(WebDefaults)}.{nameof(WebDefaults.ServiceUnavailableExceptions)} contains '{notAnException.FullName}', which is not an exception type.");
        }

        builder.Services.Configure<ServiceUnavailableOptions>(options => options.ExceptionTypes = [.. options.ExceptionTypes, .. unavailable]);
        ServiceUnavailableHandler.AddTo(builder.Services);

        // ASP.NET's web defaults also read numbers from strings, which types each number as number or string in the API's
        // document and its generated client. Controllers have their own options, while the document is made from the
        // minimal endpoints' options, so both are set.
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            JsonDefaults.Apply(options.SerializerOptions, web.EnumNaming);

            // Last, so that an app that reads JSON by reflection, or has a context of its own, reads types as it did.
            options.SerializerOptions.TypeInfoResolverChain.Add(WebJson.Default);
        });
        builder.Services.Configure<ControllerJsonOptions>(options => JsonDefaults.Apply(options.JsonSerializerOptions, web.EnumNaming));

        builder.Services.TryAddEnumerable(ServiceDescriptor.Transient<IApiDescriptionProvider, ControllerPathDescriptions>());

        // ASP.NET disables compression over HTTPS because of BREACH, which cannot apply here: only the client's own files
        // are compressed, and they hold no one's data.
        builder.Services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.MimeTypes = web.CompressedFileTypes;
        });
        return builder;
    }

    private static long? MaxRequestBodySizeOf(IConfiguration configuration)
    {
        var setting = configuration.GetSection($"{KestrelLimitsSection}:{MaxRequestBodySizeSetting}");
        return string.IsNullOrEmpty(setting.Value) ? null
            : long.TryParse(setting.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var size) ? size
            : throw new InvalidOperationException($"{setting.Path} must be a number of bytes; it is '{setting.Value}'.");
    }

    private static SettingsCheck Checked<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TSettings>(
        IConfiguration configuration, string section, TSettings settings)
        where TSettings : class
    {
        var check = new SettingsCheck(section).RejectUnknownKeys<TSettings>(configuration);
        (settings as ICheckedSettings)?.Check(check);
        return check;
    }

    // A service with its own limits may keep their settings in the same section. OwnRateLimitSettings names their type;
    // without it, the section may hold any key.
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026",
        Justification = "A key whose property trimming removed is reported as unknown, so the app fails to start instead of ignoring it.")]
    private static SettingsCheck CheckedRateLimits(IConfiguration configuration, WebDefaults web)
    {
        if (web.OwnRateLimits is null)
        {
            return Checked(configuration, RateLimitSettings.SectionName, web.RateLimits);
        }

        var check = new SettingsCheck(RateLimitSettings.SectionName);
        if (web.OwnRateLimitSettings is { } own)
        {
            check.RejectUnknownKeys(configuration, typeof(RateLimitSettings), own);
        }

        ((ICheckedSettings)web.RateLimits).Check(check);
        return check;
    }
}
