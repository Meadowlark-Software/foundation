using System.Collections.Concurrent;
using System.Diagnostics;
using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Meadowlark.Foundation.ServiceDefaults.Telemetry;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Trace;

// The only client here sends a few requests to a server on this machine, so it has no connections to pool.
// ReSharper disable ShortLivedHttpClient

namespace Meadowlark.Foundation.ServiceDefaults.Tests;

public sealed class SecretPathsTests
{
    private const string Feeds = "/api/calendar";
    private const string Secret = "8Jq2-feed-token";
    private const string HiddenFeed = $"{Feeds}/{SecretPaths.Hidden}";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // The request's scope and ASP.NET Core's own line for each request hold the path before the request is routed.
    [Theory]
    [InlineData($"{Feeds}/{Secret}.ics")]
    [InlineData($"/API/Calendar/{Secret}.ics")]
    [InlineData($"{Feeds}/{Secret}/no/such/page")]
    public async Task NothingExportedAboutARequestHoldsTheSecretInItsPath(string path)
    {
        var exported = await ExportedAsync([Feeds], path);

        Assert.DoesNotContain(exported, text => text.Contains(Secret, StringComparison.Ordinal));
        Assert.Contains(exported, text => text.StartsWith("scope RequestPath=", StringComparison.Ordinal) && text.EndsWith(SecretPaths.Hidden, StringComparison.Ordinal));
        Assert.Contains(exported, text => text.StartsWith("span url.path=", StringComparison.Ordinal) && text.EndsWith(SecretPaths.Hidden, StringComparison.Ordinal));
        Assert.Contains(exported, text => text.StartsWith("message Request starting", StringComparison.Ordinal) && text.Contains(SecretPaths.Hidden, StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheServicesOwnLogLinesHideThePathToo()
    {
        var exported = await ExportedAsync([Feeds], $"{Feeds}/{Secret}.ics");

        Assert.Contains($"message Served {HiddenFeed} to Ada", exported);
        Assert.Contains($"value Path={HiddenFeed}", exported);
        Assert.Contains("value Person=Ada", exported);
        Assert.Contains($"span name=GET {Feeds}/{{feed}}", exported);
    }

    [Fact]
    public async Task EveryOtherPathIsExportedWhole()
    {
        var exported = await ExportedAsync([Feeds], "/api/orders/17");

        Assert.Contains("scope RequestPath=/api/orders/17", exported);
        Assert.Contains("span url.path=/api/orders/17", exported);
    }

    // Shows that the checks above would see the secret if it were not hidden.
    [Fact]
    public async Task WithNoSecretPathsThePathIsExportedWhole()
    {
        var exported = await ExportedAsync([], $"{Feeds}/{Secret}.ics");

        Assert.Contains($"scope RequestPath={Feeds}/{Secret}.ics", exported);
        Assert.Contains($"span url.path={Feeds}/{Secret}.ics", exported);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/")]
    [InlineData("api/calendar")]
    [InlineData("/api/calendar/")]
    [InlineData("/api/calendar/{token}")]
    public void APathThatIsNotThePartBeforeTheSecretIsRefused(string path)
    {
        var refusal = Assert.Throws<ArgumentException>(
            () => WebApplication.CreateBuilder().AddServiceDefaults(settings => settings with { SecretPaths = [path] }));

        Assert.Contains($"The secret path is '{path}'", refusal.Message, StringComparison.Ordinal);
    }

    // Returns everything an exporter could send of the logs and spans of one request.
    private static async Task<IReadOnlyCollection<string>> ExportedAsync(IReadOnlyList<string> secretPaths, string path)
    {
        var exported = new ConcurrentQueue<string>();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders().SetMinimumLevel(LogLevel.Trace);
        builder.AddServiceDefaults(settings => settings with { SecretPaths = secretPaths });
        builder.Services.ConfigureOpenTelemetryLoggerProvider(logging => logging.AddProcessor(new LogText(exported)));
        builder.Services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddProcessor(new SpanText(exported)));
        await using var app = builder.Build();
        app.MapGet($"{Feeds}/{{feed}}", (HttpContext context, ILogger<SecretPathsTests> logger) =>
        {
            logger.LogInformation("Served {Path} to {Person}", context.Request.Path, "Ada");
            return "BEGIN:VCALENDAR";
        });
        await app.StartAsync(Token);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Token);
        // A request's span ends after its answer is sent, and stopping waits for it.
        await app.StopAsync(Token);
        return exported;
    }

    private sealed class LogText(ConcurrentQueue<string> exported) : BaseProcessor<LogRecord>
    {
        public override void OnEnd(LogRecord data)
        {
            exported.Enqueue($"body {data.Body}");
            exported.Enqueue($"message {data.FormattedMessage}");
            foreach (var value in data.Attributes ?? [])
            {
                exported.Enqueue($"value {value.Key}={value.Value}");
            }

            data.ForEachScope(
                (scope, texts) =>
                {
                    foreach (var value in scope)
                    {
                        texts.Enqueue($"scope {value.Key}={value.Value}");
                    }
                },
                exported);
        }
    }

    private sealed class SpanText(ConcurrentQueue<string> exported) : BaseProcessor<Activity>
    {
        public override void OnEnd(Activity data)
        {
            exported.Enqueue($"span name={data.DisplayName}");
            foreach (var tag in data.TagObjects)
            {
                exported.Enqueue($"span {tag.Key}={tag.Value}");
            }
        }
    }
}
