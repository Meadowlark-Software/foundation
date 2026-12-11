using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.ServiceDefaults.Health;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Meadowlark.Foundation.ServiceDefaults.DependencyInjection;

/// <summary>Adds what every service shares: telemetry, health checks and service discovery.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class ServiceDefaultsHostApplicationBuilderExtensions
{
    /// <summary>The variable that, when set, sends telemetry to an OTLP endpoint, such as the Aspire dashboard.</summary>
    internal const string OtlpEndpointVariable = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>The meters the Foundation packages record on: jobs, outbox deliveries and refused requests.</summary>
    internal const string FoundationMeters = "Meadowlark.Foundation.*";

    /// <summary>
    /// The activity source and meter Npgsql records its commands and connection pools on, as <c>Npgsql.OpenTelemetry</c>
    /// subscribes to them; a service that does not use Postgres records nothing on them.
    /// </summary>
    internal const string Npgsql = "Npgsql";

    /// <summary>
    /// Adds OpenTelemetry logs, metrics and traces, Npgsql's commands and connection pools among them, exported over OTLP
    /// when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is set;
    /// a <c>self</c> check tagged <see cref="HealthEndpoints.LiveTag"/>; the health server, on the port the
    /// <c>Health</c> section sets; and service discovery for every <see cref="System.Net.Http.HttpClient"/>.
    /// </summary>
    /// <remarks>
    /// It adds no resilience handler to HTTP clients: retries that suit one source can break another, so each typed
    /// client adds the handling its source allows.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// The <c>Health</c> section holds a key no setting reads, or a port out of range; every such mistake is named.
    /// </exception>
    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder =>
        builder.AddServiceDefaults(settings => settings);

    /// <summary>
    /// Adds what every service shares as <see cref="AddServiceDefaults{TBuilder}(TBuilder)"/> does, with the settings
    /// read from configuration changed by <paramref name="configure"/>, such as
    /// <c>settings =&gt; settings with { Meters = ["Orders"] }</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The <c>Health</c> section holds a key no setting reads, or the health port is out of range once configured;
    /// every such mistake is named.
    /// </exception>
    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder, Func<ServiceDefaultSettings, ServiceDefaultSettings> configure)
        where TBuilder : IHostApplicationBuilder
    {
        var settings = configure(new ServiceDefaultSettings
        {
            Health = builder.Configuration.GetSection(HealthEndpointSettings.SectionName).Get<HealthEndpointSettings>() ?? new HealthEndpointSettings(),
        });
        SettingsCheck.ThrowIfAny(new SettingsCheck(HealthEndpointSettings.SectionName)
            .RejectUnknownKeys(builder.Configuration, typeof(HealthEndpointSettings))
            .Validate(settings.Health));

        builder.AddOpenTelemetry(settings);
        builder.AddHealthServer(settings.Health);
        builder.Services.AddServiceDiscovery();
        builder.Services.ConfigureHttpClientDefaults(http => http.AddServiceDiscovery());
        return builder;
    }

    private static void AddOpenTelemetry(this IHostApplicationBuilder builder, ServiceDefaultSettings settings)
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter(FoundationMeters)
                .AddMeter(Npgsql)
                .AddMeter([.. settings.Meters]))
            .WithTracing(tracing => tracing
                .AddSource(builder.Environment.ApplicationName)
                .AddSource(Npgsql)
                .AddSource([.. settings.ActivitySources])
                .AddAspNetCoreInstrumentation(aspNetCore => aspNetCore.Filter = context => !IsProbe(context.Request.Path))
                .AddHttpClientInstrumentation());

        if (!string.IsNullOrWhiteSpace(builder.Configuration[OtlpEndpointVariable]))
        {
            builder.Services.AddOpenTelemetry().UseOtlpExporter();
        }
    }

    private static void AddHealthServer(this IHostApplicationBuilder builder, HealthEndpointSettings settings)
    {
        builder.Services.AddHealthChecks().AddCheck("self", () => HealthCheckResult.Healthy(), [HealthEndpoints.LiveTag]);
        builder.Services.AddSingleton(settings);
        builder.Services.AddHostedService<HealthEndpointServer>();
    }

    // Probes come every few seconds; tracing them would bury the requests that matter.
    private static bool IsProbe(PathString path) =>
        path.StartsWithSegments(HealthEndpoints.LivePath, StringComparison.Ordinal) || path.StartsWithSegments(HealthEndpoints.ReadyPath, StringComparison.Ordinal);
}
