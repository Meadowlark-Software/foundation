using System.Diagnostics.Metrics;
using System.Net;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class CrossSiteProtectionTests : IAsyncLifetime
{
    private const string Things = "/things";

    private readonly LoopbackSite _site;
    private MetricCollector<long>? _refusals;

    public CrossSiteProtectionTests()
    {
        _site = WebSite.Create(
            app =>
            {
                app.UseCrossSiteProtection();
                app.MapPost(Things, () => Results.NoContent());
                app.MapGet(Things, () => Results.NoContent());
            });
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // The site's own meter factory, so a test running at the same time on a meter of the same name is not counted.
    public async ValueTask InitializeAsync()
    {
        await _site.StartAsync(Token);
        _refusals = new MetricCollector<long>(_site.Services.GetRequiredService<IMeterFactory>(), WebMetrics.MeterName, "meadowlark.web.refusals");
    }

    public async ValueTask DisposeAsync()
    {
        _refusals?.Dispose();
        await _site.DisposeAsync();
    }

    [Fact]
    public async Task AChangeFromASiblingSubdomainIsRefusedAndReported()
    {
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(HttpMethod.Post, "same-site"));

        Assert.Contains("same-site", Assert.Single(_site.Logs.GetSnapshot(), logged => logged.Level >= LogLevel.Warning).Message, StringComparison.Ordinal);
        var counted = Assert.Single(_refusals!.GetMeasurementSnapshot());
        Assert.Equal("crossSite", counted.Tags["reason"]);
    }

    [Theory]
    [InlineData("same-origin")]
    [InlineData(null)]
    public async Task AChangeFromTheSiteItselfOrFromSomethingNotABrowserGoesThrough(string? site) =>
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(HttpMethod.Post, site));

    [Fact]
    public async Task AReadFromAnywhereGoesThrough() =>
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(HttpMethod.Get, "cross-site"));

    private async Task<HttpStatusCode> SendAsync(HttpMethod method, string? site)
    {
        using var request = new HttpRequestMessage(method, Things);
        if (site is not null)
        {
            request.Headers.Add("Sec-Fetch-Site", site);
        }

        using var response = await _site.Client.SendAsync(request, Token);
        return response.StatusCode;
    }
}
