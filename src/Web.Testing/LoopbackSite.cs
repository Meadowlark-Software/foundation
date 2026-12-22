using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// Represents a web site on its own loopback port that runs a service's whole pipeline, for tests that send real HTTP.
/// </summary>
/// <remarks>
/// <para>
/// Unlike an in-memory test server, the site runs Kestrel, so the pipeline handles connections, addresses, and headers as
/// in production. Each site takes a free port, so tests can run in parallel.
/// </para>
/// <para>
/// In every environment, not only <c>Development</c>, the site validates every registration on build and rejects a scoped
/// service resolved from the root. A <c>UseDefaultServiceProvider</c> call in <see cref="LoopbackSiteOptions.Register"/>
/// replaces these options.
/// </para>
/// <para>
/// The site keeps its data protection keys in memory unless <see cref="LoopbackSiteOptions.Register"/> stores them
/// elsewhere, such as with <c>AddPostgresDataProtection</c>. For two sites to read each other's sessions, give them the
/// same keys, such as one <c>EphemeralDataProtectionProvider</c> registered in both as <c>IDataProtectionProvider</c>.
/// </para>
/// </remarks>
public sealed class LoopbackSite : IAsyncDisposable
{
    private const string Loopback = "http://127.0.0.1:0";
    private const string AllowedHosts = "AllowedHosts";
    private const string LoopbackHosts = "127.0.0.1;localhost";

    private readonly WebApplication _app;
    private readonly List<HttpClient> _clients = [];
    private readonly bool _signsIn;
    private Uri? _address;

    /// <summary>Initializes a new instance of the <see cref="LoopbackSite"/> class.</summary>
    /// <param name="options">The registrations, pipeline, and settings of the site.</param>
    /// <exception cref="AggregateException">A registered service depends on one that is not registered.</exception>
    /// <remarks>
    /// The constructor runs the registrations and the pipeline. The site does not listen until <see cref="StartAsync"/> is
    /// called.
    /// </remarks>
    public LoopbackSite(LoopbackSiteOptions options)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = options.Environment });
        builder.WebHost.UseUrls(Loopback);
        // AddWebDefaults requires AllowedHosts outside Development; these are the names the site's clients use.
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [AllowedHosts] = LoopbackHosts });
        builder.Configuration.AddInMemoryCollection(options.Settings);
        builder.Logging.ClearProviders().AddFakeLogging();

        // Before Register, so that a site can replace these options. ASP.NET sets them only in Development, which an IDE sets and
        // the command line does not, so a missing service would fail a test on one machine and pass on another.
        builder.Host.UseDefaultServiceProvider(provider =>
        {
            provider.ValidateOnBuild = true;
            provider.ValidateScopes = true;
        });

        // Before Register, so that a site can keep its keys elsewhere. Outside Development, AddCookieSignIn fails to start
        // unless a key repository is configured, and the default one is the user's home directory.
        builder.Services.Configure<KeyManagementOptions>(keys => keys.XmlRepository = new MemoryKeys());
        options.Register?.Invoke(builder);

        _app = builder.Build();
        if (options.WebRoot is not null)
        {
            _app.Environment.WebRootFileProvider = options.WebRoot;
        }

        options.Pipeline(_app);
        if (options.TestSignIn)
        {
            _signsIn = true;
            _app.MapPost(TestSignInPath, SignInAsync).AllowAnonymous().ExcludeFromDescription();
        }

        Logs = _app.Services.GetFakeLogCollector();
    }

    /// <summary>The path of the test sign-in that <see cref="LoopbackSiteOptions.TestSignIn"/> maps.</summary>
    public const string TestSignInPath = "/test-sign-in";

    /// <summary>Gets the logs the site writes, from <see cref="LogLevel.Information"/> up unless the settings say otherwise.</summary>
    /// <remarks>The site does not write its logs to the console.</remarks>
    public FakeLogCollector Logs { get; }

    /// <summary>Gets the site's services, as the pipeline sees them.</summary>
    public IServiceProvider Services => _app.Services;

    /// <summary>Gets the site's address, such as <c>http://127.0.0.1:52114/</c>.</summary>
    /// <exception cref="InvalidOperationException">The site has not started.</exception>
    public Uri Address => _address ?? throw new InvalidOperationException("The site has no address until StartAsync has finished.");

    /// <summary>Gets a client that sends relative requests to the site, once started, and keeps no cookies.</summary>
    public HttpClient Client { get; } = new(new SocketsHttpHandler { UseCookies = false });

    /// <summary>
    /// Creates a client that sends relative requests to the site and keeps the cookies it sets, through
    /// <see cref="LoopbackCookies"/>.
    /// </summary>
    /// <returns>A client that keeps cookies, including Secure ones, as a browser does on <c>localhost</c>, and follows no redirects.</returns>
    /// <exception cref="InvalidOperationException">The site has not started.</exception>
    /// <remarks>Each call creates a client with its own cookies, for a different person. The site disposes the clients.</remarks>
    public HttpClient ClientKeepingCookies()
    {
        var client = new HttpClient(new LoopbackCookies()) { BaseAddress = Address };
        lock (_clients)
        {
            _clients.Add(client);
        }

        return client;
    }

    /// <summary>
    /// Creates a client that keeps cookies, as <see cref="ClientKeepingCookies"/> does, and signs it in as the given person
    /// through the site's test sign-in. Its requests carry the service's own session.
    /// </summary>
    /// <param name="key">The person's <c>NameIdentifier</c> claim, or <see langword="null"/> to omit it.</param>
    /// <param name="name">The person's <c>Name</c> claim, which need not be ASCII, or <see langword="null"/> to omit it.</param>
    /// <param name="roles">
    /// The person's <c>Role</c> claims, kept in the session, in addition to any that <c>AddPersonRoles</c> gives them; or
    /// <see langword="null"/>.
    /// </param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the client, signed in as the person.</returns>
    /// <exception cref="ArgumentException">Neither <paramref name="key"/> nor <paramref name="name"/> is given.</exception>
    /// <exception cref="InvalidOperationException">
    /// The site has not started, or <see cref="LoopbackSiteOptions.TestSignIn"/> is not set.
    /// </exception>
    /// <exception cref="HttpRequestException">The sign-in failed, such as when the app registers no sign-in scheme.</exception>
    /// <remarks>The person's claims are those <see cref="TestPeople.SignedIn"/> gives. The site disposes the client.</remarks>
    public async Task<HttpClient> ClientSignedInAsAsync(
        string? key = null, string? name = null, IReadOnlyCollection<string>? roles = null, CancellationToken cancellationToken = default)
    {
        if (!_signsIn)
        {
            throw new InvalidOperationException("The site has no test sign-in. Set LoopbackSiteOptions.TestSignIn to true.");
        }

        var client = ClientKeepingCookies();
        using var request = new HttpRequestMessage(HttpMethod.Post, TestSignInPath);
        Testing.TestSignIn.Name(request.Headers, key, name, roles, []);
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return client;
    }

    /// <summary>Starts listening on a free loopback port.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _app.StartAsync(cancellationToken);
        _address = new Uri(_app.Urls.Single());
        Client.BaseAddress = _address;
    }

    private static async Task SignInAsync(HttpContext context)
    {
        if (Testing.TestSignIn.PersonOf(context.Request) is not { } person)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        await context.SignInAsync(person);
        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    /// <summary>Stops the site, disposes the clients it created, and releases its port.</summary>
    /// <returns>A task that represents the asynchronous dispose operation.</returns>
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
