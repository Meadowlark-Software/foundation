using System.Net;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Meadowlark.Foundation.Web.Tests;

/// <summary>
/// The cross-site guard and the 503 handler used to log the request's path, which wrote a private calendar feed's token to
/// every log provider.
/// </summary>
public sealed class SecretInPathTests : IAsyncLifetime
{
    private const string Secret = "8Jq2-feed-token";
    private const string Feed = $"/api/calendar/{Secret}.ics";
    private const string FeedRoute = "/api/calendar/{token}.ics";
    private const string NoSuchPage = $"/api/no-such-page/{Secret}";
    private const string FailsBeforeRouting = "Fails-Before-Routing";

    private readonly LoopbackSite _site = WebSite.Create(
        app =>
        {
            app.UseProblemAnswers();
            app.UseCrossSiteProtection();
            app.Use((context, next) => context.Request.Headers.ContainsKey(FailsBeforeRouting) ? throw new TimeoutException("The store timed out.") : next(context));
            app.UseRouting();
            app.MapGet(FeedRoute, IResult (string token) => throw new TimeoutException("The store timed out."));
            app.MapPost(FeedRoute, (string token) => Results.NoContent());
        },
        defaults: web => web with { ServiceUnavailableExceptions = [typeof(TimeoutException)] },
        settings: new Dictionary<string, string?> { ["Logging:LogLevel:Microsoft.AspNetCore"] = "Warning" });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Theory]
    [InlineData(Feed)]
    [InlineData(NoSuchPage)]
    public async Task ARefusedCrossSiteRequestIsLoggedWithoutItsPath(string path)
    {
        var logged = await WarningAsync(HttpMethod.Post, path, "Sec-Fetch-Site", "cross-site", HttpStatusCode.Forbidden);

        Assert.StartsWith("Refused a POST request because the browser reported that it came from cross-site", logged.Message, StringComparison.Ordinal);
    }

    // The exception handler clears the request's endpoint before it calls the handlers.
    [Fact]
    public async Task AnUnavailableServiceIsLoggedWithTheRouteOfTheRequest()
    {
        var logged = await WarningAsync(HttpMethod.Get, Feed, header: null, value: null, HttpStatusCode.ServiceUnavailable);

        Assert.StartsWith($"Answered GET {FeedRoute} with 503", logged.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Feed)]
    [InlineData(NoSuchPage)]
    public async Task AServiceUnavailableBeforeRoutingIsLoggedWithoutThePath(string path)
    {
        var logged = await WarningAsync(HttpMethod.Get, path, FailsBeforeRouting, "true", HttpStatusCode.ServiceUnavailable);

        Assert.StartsWith("Answered GET (no route) with 503", logged.Message, StringComparison.Ordinal);
    }

    /// <summary>Sends the request, checks that no log message or value holds the secret, and returns the one warning.</summary>
    private async Task<FakeLogRecord> WarningAsync(HttpMethod method, string path, string? header, string? value, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(method, path);
        if (header is not null)
        {
            request.Headers.Add(header, value);
        }

        using var answer = await _site.Client.SendAsync(request, Token);

        Assert.Equal(expected, answer.StatusCode);
        var logs = _site.Logs.GetSnapshot();
        Assert.All(logs, record =>
        {
            Assert.DoesNotContain(Secret, record.Message, StringComparison.Ordinal);
            Assert.All(record.StructuredState ?? [], pair => Assert.DoesNotContain(Secret, pair.Value ?? string.Empty, StringComparison.Ordinal));
        });
        return Assert.Single(logs, record => record.Level >= LogLevel.Warning);
    }
}
