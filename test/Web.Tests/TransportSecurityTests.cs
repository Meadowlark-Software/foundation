using Meadowlark.Foundation.Web.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class TransportSecurityTests
{
    private const string AYear = "max-age=31536000";
    private const string ContainerProxy = "10.0.4.17";

    // ASP.NET sends no HSTS to localhost, so the requests name the site.
    private const string SiteHost = "concerts.example";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AListedProxySaysTheRequestCameOverHttpsAndBrowsersAreToldToStayOnIt()
    {
        // ASP.NET always trusts the machine itself, which is where the test's requests come from.
        await using var site = await StartAsync("Production");

        using var response = await SendAsync(site, forwardedProto: "https");

        Assert.Equal("https", await response.Content.ReadAsStringAsync(Token));
        Assert.Equal(AYear, response.Headers.GetValues("Strict-Transport-Security").Single());
    }

    [Fact]
    public async Task SubdomainsAreHeldToHttpsOnlyWhenSet()
    {
        await using var site = await StartAsync("Production", new() { ["Hsts:IncludeSubDomains"] = "true" });

        using var response = await SendAsync(site, forwardedProto: "https");

        Assert.Equal($"{AYear}; includeSubDomains", response.Headers.GetValues("Strict-Transport-Security").Single());
    }

    [Fact]
    public async Task DevelopmentIsNotHeldToHttps()
    {
        await using var site = await StartAsync("Development");

        using var response = await SendAsync(site, forwardedProto: "https");

        Assert.False(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Theory]
    [InlineData("ForwardedHeaders:KnownProxies:0", "10.0.0.300", "KnownProxies")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "10.0.0.0/33", "KnownNetworks")]
    [InlineData("ForwardedHeaders:ForwardLimit", "0", "ForwardLimit")]
    public void AMistypedProxySettingStopsTheStart(string key, string value, string named)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [key] = value });

        var error = Assert.Throws<InvalidOperationException>(() => builder.AddWebDefaults());

        Assert.Contains(named, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnlistedProxyIsReportedOnceForItsAddress()
    {
        using var logs = new RecordingLoggerProvider();
        using var factory = LoggerFactory.Create(logging => logging.AddProvider(logs));
        var warning = new UnlistedProxyWarning(factory.CreateLogger<UnlistedProxyWarning>());

        warning.Check(FromProxy(ContainerProxy));
        warning.Check(FromProxy(ContainerProxy));

        Assert.Contains(ContainerProxy, Assert.Single(logs.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public void AListedProxyIsNotReported()
    {
        using var logs = new RecordingLoggerProvider();
        using var factory = LoggerFactory.Create(logging => logging.AddProvider(logs));
        var warning = new UnlistedProxyWarning(factory.CreateLogger<UnlistedProxyWarning>());
        var context = FromProxy(ContainerProxy);
        context.Request.Headers["X-Original-Proto"] = "http";

        warning.Check(context);

        Assert.Empty(logs.Warnings);
    }

    private static DefaultHttpContext FromProxy(string address)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(address);
        context.Request.Headers["X-Forwarded-Proto"] = "https";
        return context;
    }

    private static async Task<TestSite> StartAsync(string environment, Dictionary<string, string?>? settings = null)
    {
        var site = new TestSite(
            app =>
            {
                app.UseTransportSecurity();
                app.MapGet("/scheme", (HttpRequest request) => request.Scheme);
            },
            environment,
            settings);
        await site.StartAsync(Token);
        return site;
    }

    private static async Task<HttpResponseMessage> SendAsync(TestSite site, string forwardedProto)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/scheme");
        request.Headers.Host = SiteHost;
        request.Headers.Add("X-Forwarded-Proto", forwardedProto);
        return await site.Client.SendAsync(request, Token);
    }
}
