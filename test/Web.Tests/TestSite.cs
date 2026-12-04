using Meadowlark.Foundation.Web.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.Tests;

/// <summary>A site with the web defaults, listening on a loopback port of its own, with the client's build embedded.</summary>
public sealed class TestSite : IAsyncDisposable
{
    private const string Loopback = "http://127.0.0.1:0";

    private readonly WebApplication _app;

    public TestSite(
        Action<WebApplication> pipeline,
        string environment = "Production",
        IReadOnlyDictionary<string, string?>? settings = null,
        Action<WebApplicationBuilder>? services = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseUrls(Loopback);
        builder.Configuration.AddInMemoryCollection(settings ?? new Dictionary<string, string?>());
        builder.Logging.ClearProviders().AddProvider(Logs);
        builder.AddWebDefaults();
        services?.Invoke(builder);

        _app = builder.Build();
        _app.Environment.WebRootFileProvider = new EmbeddedFileProvider(typeof(TestSite).Assembly, $"{typeof(TestSite).Namespace}.wwwroot");
        pipeline(_app);
    }

    public RecordingLoggerProvider Logs { get; } = new();

    public HttpClient Client { get; } = new();

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _app.StartAsync(cancellationToken);
        Client.BaseAddress = new Uri(_app.Urls.Single());
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.StopAsync(CancellationToken.None);
        await _app.DisposeAsync();
        Logs.Dispose();
    }
}
