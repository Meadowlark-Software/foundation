using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// A web site on a loopback port of its own, so a test sends real HTTP through the service's whole pipeline, with every
/// log kept in <see cref="Logs"/> instead of written out.
/// </summary>
/// <remarks>
/// Unlike an in-memory test server, it runs Kestrel, so what the pipeline does with connections, addresses and headers
/// is what production does. Each site takes a free port, so tests run in parallel. It checks every registration when it
/// builds, and refuses a scoped service resolved from the root, in every environment: ASP.NET does both only in
/// <c>Development</c>, which an IDE sets and the command line does not, so a missing service would otherwise fail a test
/// on one machine and pass it on another. Its data protection keys last as long as it does, unless <c>Register</c>
/// keeps them somewhere else, so two sites read each other's sessions only when a test gives them the same keys.
/// </remarks>
public sealed class LoopbackSite : IAsyncDisposable
{
    private const string Loopback = "http://127.0.0.1:0";
    private const string AllowedHosts = "AllowedHosts";
    private const string LoopbackHosts = "127.0.0.1;localhost";

    private readonly WebApplication _app;
    private readonly List<HttpClient> _clients = [];
    private Uri? _address;

    /// <summary>Builds the site, running the registrations and the pipeline; nothing listens until <see cref="StartAsync"/>.</summary>
    /// <exception cref="AggregateException">A registered service needs one that is not registered.</exception>
    public LoopbackSite(LoopbackSiteOptions options)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = options.Environment });
        builder.WebHost.UseUrls(Loopback);
        // The loopback names its clients reach it by, which AddWebDefaults requires of a site outside Development.
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [AllowedHosts] = LoopbackHosts });
        builder.Configuration.AddInMemoryCollection(options.Settings);
        builder.Logging.ClearProviders().AddFakeLogging();

        // Before Register, so a site that sets its own service provider options replaces these.
        builder.Host.UseDefaultServiceProvider(provider =>
        {
            provider.ValidateOnBuild = true;
            provider.ValidateScopes = true;
        });

        // Before Register too, so a site that keeps its keys somewhere else does; AddCookieSignIn refuses to start outside
        // Development with no place named.
        builder.Services.Configure<KeyManagementOptions>(keys => keys.XmlRepository = new MemoryKeys());
        options.Register?.Invoke(builder);

        _app = builder.Build();
        if (options.WebRoot is not null)
        {
            _app.Environment.WebRootFileProvider = options.WebRoot;
        }

        options.Pipeline(_app);
        Logs = _app.Services.GetFakeLogCollector();
    }

    /// <summary>Every log the site writes, at every level from <see cref="LogLevel.Information"/> up unless the settings say otherwise.</summary>
    public FakeLogCollector Logs { get; }

    /// <summary>The site's services, as the pipeline sees them.</summary>
    public IServiceProvider Services => _app.Services;

    /// <summary>The site's address, such as <c>http://127.0.0.1:52114/</c>.</summary>
    /// <exception cref="InvalidOperationException">The site has not started.</exception>
    public Uri Address => _address ?? throw new InvalidOperationException("The site has no address until StartAsync has finished.");

    /// <summary>A client whose relative requests go to the site, once it has started; it keeps no cookies of its own.</summary>
    public HttpClient Client { get; } = new(new SocketsHttpHandler { UseCookies = false });

    /// <summary>
    /// A client whose relative requests go to the site, keeping the cookies it sets, Secure ones included, as a browser
    /// does on <c>localhost</c>, through <see cref="LoopbackCookies"/>, and following no redirects. Each call gives a client
    /// of its own, for a person of its own; the site disposes them.
    /// </summary>
    /// <exception cref="InvalidOperationException">The site has not started.</exception>
    public HttpClient ClientKeepingCookies()
    {
        var client = new HttpClient(new LoopbackCookies()) { BaseAddress = Address };
        lock (_clients)
        {
            _clients.Add(client);
        }

        return client;
    }

    /// <summary>Starts listening on a free loopback port.</summary>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _app.StartAsync(cancellationToken);
        _address = new Uri(_app.Urls.Single());
        Client.BaseAddress = _address;
    }

    /// <summary>Stops the site, disposes the clients it gave, and lets its port go.</summary>
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        lock (_clients)
        {
            foreach (var client in _clients)
            {
                client.Dispose();
            }

            _clients.Clear();
        }

        await _app.StopAsync(CancellationToken.None);
        await _app.DisposeAsync();
    }
}
