using Meadowlark.Foundation.ServiceDefaults.Health;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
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
    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.AddOpenTelemetry();
        builder.AddHealthServer();
        builder.Services.AddServiceDiscovery();
        builder.Services.ConfigureHttpClientDefaults(http => http.AddServiceDiscovery());
        return builder;
    }

    private static void AddOpenTelemetry(this IHostApplicationBuilder builder)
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
                .AddMeter(Npgsql))
            .WithTracing(tracing => tracing
                .AddSource(builder.Environment.ApplicationName)
                .AddSource(Npgsql)
                .AddAspNetCoreInstrumentation(aspNetCore => aspNetCore.Filter = context => !IsProbe(context.Request.Path))
                .AddHttpClientInstrumentation());

        if (!string.IsNullOrWhiteSpace(builder.Configuration[OtlpEndpointVariable]))
        {
            builder.Services.AddOpenTelemetry().UseOtlpExporter();
        }
    }

    private static void AddHealthServer(this IHostApplicationBuilder builder)
    {
        builder.Services.AddHealthChecks().AddCheck("self", () => HealthCheckResult.Healthy(), [HealthEndpoints.LiveTag]);
        builder.Services.AddOptions<HealthEndpointSettings>()
            .Bind(builder.Configuration.GetSection(HealthEndpointSettings.SectionName))
            .ValidateOnStart();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<HealthEndpointSettings>, HealthEndpointSettingsValidator>());
        builder.Services.AddHostedService<HealthEndpointServer>();
    }

    // Probes come every few seconds; tracing them would bury the requests that matter.
    private static bool IsProbe(PathString path) =>
        path.StartsWithSegments(HealthEndpoints.LivePath, StringComparison.Ordinal) || path.StartsWithSegments(HealthEndpoints.ReadyPath, StringComparison.Ordinal);
}
