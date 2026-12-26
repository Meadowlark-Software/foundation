using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.ServiceDefaults.Health;
using Meadowlark.Foundation.ServiceDefaults.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Meadowlark.Foundation.ServiceDefaults.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that add telemetry, health checks, and service discovery to a host.</summary>
public static class ServiceDefaultsHostApplicationBuilderExtensions
{
    /// <summary>The name of the variable that, when set, sends telemetry to an OTLP endpoint, such as the Aspire dashboard.</summary>
    internal const string OtlpEndpointVariable = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>The pattern of the Foundation packages' meter and activity source names.</summary>
    internal const string Foundation = "Meadowlark.Foundation.*";

    /// <summary>The name of the activity source and meter on which Npgsql records commands and connection pools.</summary>
    internal const string Npgsql = "Npgsql";

    /// <summary>
    /// Adds OpenTelemetry logs, metrics, and traces, a <c>self</c> health check, the health server, and service discovery
    /// for every <see cref="System.Net.Http.HttpClient"/>.
    /// </summary>
    /// <typeparam name="TBuilder">The type of the host application builder.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// The <c>Health</c> section contains a key no setting reads, or the port is out of range. The message names each
    /// problem.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Telemetry is exported over OTLP when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is set. The <c>self</c> check is tagged
    /// <see cref="HealthEndpoints.LiveTag"/>. The health server starts only if the <c>Health</c> section sets a port.
    /// Requests to the probes are not traced.
    /// </para>
    /// <para>
    /// No resilience handler is added to HTTP clients. Add one to each typed client, with the retries its source allows.
    /// </para>
    /// </remarks>
    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder =>
        builder.AddServiceDefaults(settings => settings);

    /// <summary>
    /// Adds telemetry, health checks, and service discovery as <see cref="AddServiceDefaults{TBuilder}(TBuilder)"/> does,
    /// with settings changed in code.
    /// </summary>
    /// <typeparam name="TBuilder">The type of the host application builder.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <param name="configure">
    /// A function that returns the settings to use from those read from configuration, such as
    /// <c>settings =&gt; settings with { Meters = ["Orders"] }</c>.
    /// </param>
    /// <returns>The same builder, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// The <c>Health</c> section contains a key no setting reads, or the configured port is out of range. The message
    /// names each problem.
    /// </exception>
    /// <exception cref="ArgumentException">A path in <see cref="ServiceDefaultSettings.SecretPaths"/> is not a path such as <c>/api/calendar</c>.</exception>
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
                .AddMeter(Foundation)
                .AddMeter(Npgsql)
                .AddMeter([.. settings.Meters]))
            .WithTracing(tracing => tracing
                .AddSource(builder.Environment.ApplicationName)
                .AddSource(Foundation)
                .AddSource(Npgsql)
                .AddSource([.. settings.ActivitySources])
                .AddAspNetCoreInstrumentation(aspNetCore => aspNetCore.Filter = context => !IsProbe(context.Request.Path))
                .AddHttpClientInstrumentation());

        if (settings.SecretPaths.Count > 0)
        {
            builder.Services.HideSecretPaths(SecretPaths.Of(settings.SecretPaths));
        }

        if (!string.IsNullOrWhiteSpace(builder.Configuration[OtlpEndpointVariable]))
        {
            builder.Services.AddOpenTelemetry().UseOtlpExporter();
        }
    }

    // Called after OpenTelemetry's logger provider is registered, whose scopes this replaces.
    private static void HideSecretPaths(this IServiceCollection services, SecretPaths paths)
    {
        services.AddSingleton(paths);
        services.ConfigureOpenTelemetryLoggerProvider(logging => logging.AddProcessor<SecretPathLogProcessor>());
        services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddProcessor<SecretPathSpanProcessor>());
        services.AddSingleton<ILoggerProvider>(provider => new SecretPathLoggerProvider(
            provider.GetRequiredService<SecretPaths>(),
            () => provider.GetServices<ILoggerProvider>().OfType<OpenTelemetryLoggerProvider>()));
    }

    private static void AddHealthServer(this IHostApplicationBuilder builder, HealthEndpointSettings settings)
    {
        builder.Services.AddHealthChecks().AddCheck("self", () => HealthCheckResult.Healthy(), [HealthEndpoints.LiveTag]);
        builder.Services.AddSingleton(settings);
        builder.Services.AddHostedService<HealthEndpointServer>();
    }

    // Probes arrive every few seconds, so their traces would hide those of other requests.
    private static bool IsProbe(PathString path) =>
        path.StartsWithSegments(HealthEndpoints.LivePath, StringComparison.Ordinal) || path.StartsWithSegments(HealthEndpoints.ReadyPath, StringComparison.Ordinal);
}
