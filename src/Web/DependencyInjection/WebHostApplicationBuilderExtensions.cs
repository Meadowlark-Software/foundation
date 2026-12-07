using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.DependencyInjection;

/// <summary>Registers what the steps in <see cref="WebPipelineExtensions"/> need.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class WebHostApplicationBuilderExtensions
{
    /// <summary>
    /// Binds the trusted proxies from the <c>ForwardedHeaders</c> section (<c>KnownProxies</c>, <c>KnownNetworks</c>,
    /// <c>ForwardLimit</c> and <c>TrustAnyProxy</c>) and whether HSTS covers subdomains from <c>Hsts:IncludeSubDomains</c>, and registers
    /// compression for the client's files, the problem details <c>UseProblemAnswers</c> writes, and the rate limits
    /// <c>UseRateLimits</c> applies, from the <c>RateLimits</c> section.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// A listed proxy is not an address or a network, the forward limit or a rate limit is below 1, or ASP.NET reads the
    /// forwarded headers itself with no proxy listed and <c>TrustAnyProxy</c> not set.
    /// </exception>
    public static IHostApplicationBuilder AddWebDefaults(this IHostApplicationBuilder builder)
    {
        var forwarded = builder.Configuration.GetSection(ForwardedHeadersSettings.SectionName).Get<ForwardedHeadersSettings>()
            ?? new ForwardedHeadersSettings();
        var reading = new ForwardedHeadersReading(
            string.Equals(builder.Configuration[ForwardedHeadersSettings.AspNetReadsHeaders], "true", StringComparison.OrdinalIgnoreCase));
        forwarded.ThrowIfInvalid(reading.ByAspNet);
        builder.Services.Configure<ForwardedHeadersOptions>(forwarded.ApplyTo);
        builder.Services.AddSingleton(reading);
        builder.Services.AddSingleton(services => new UnlistedProxyGuard(
            services.GetRequiredService<ILogger<UnlistedProxyGuard>>(),
            refuses: !services.GetRequiredService<IHostEnvironment>().IsDevelopment()));

        var hsts = builder.Configuration.GetSection(HstsSettings.SectionName).Get<HstsSettings>() ?? new HstsSettings();
        builder.Services.Configure<HstsOptions>(hsts.ApplyTo);

        var rateLimits = builder.Configuration.GetSection(RateLimitSettings.SectionName).Get<RateLimitSettings>() ?? new RateLimitSettings();
        rateLimits.ThrowIfInvalid();
        builder.Services.AddRateLimiter(rateLimits.ApplyTo);
        builder.Services.AddSingleton(rateLimits);

        builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemShape.Apply);

        // Over HTTPS too, which ASP.NET leaves off because of BREACH: UseClientFiles compresses only the client's own
        // files, which hold nothing about anyone, so it cannot apply.
        builder.Services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.MimeTypes = ClientPages.CompressedTypes;
        });
        return builder;
    }
}
