using System.Security.Claims;
using Meadowlark.Foundation.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.Logging.Testing;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// Represents a <see cref="LoopbackSite"/> that runs a service's endpoints behind <c>UseWebDefaults</c>, with a test
/// sign-in in place of the session cookie, so a test sends requests as a person without signing them in.
/// </summary>
/// <remarks>
/// <para>
/// It registers <c>AddWebDefaults</c>, a sign-in that trusts the person a <see cref="ClientSignedInAs"/> client names,
/// and the fallback policy <c>AddCookieSignIn</c> sets, then <see cref="ApiSiteOptions.Register"/>. It runs
/// <c>UseWebDefaults</c> without the client's files, with <see cref="ApiSiteOptions.Prefix"/> as the API's prefix, and
/// maps the endpoints under <see cref="ApiSiteOptions.Prefix"/>, rejecting a request that fails its type's data
/// annotations as <c>MapApi</c> does. So the endpoints run behind the cross-site guard, the security headers, the
/// problem responses and the rate limits, as in the service.
/// </para>
/// <para>
/// Its clients send no <c>Sec-Fetch-Site</c> header, which the cross-site guard allows, as it does any caller that is
/// not a browser. A test of a cross-site rejection sets the header on its request, such as
/// <c>Sec-Fetch-Site: cross-site</c>.
/// </para>
/// </remarks>
public sealed class ApiSite : IAsyncDisposable
{
    private readonly LoopbackSite _site;
    private readonly List<HttpClient> _people = [];
    private readonly RecordedSignOuts _signOuts = new();

    /// <summary>Initializes a new instance of the <see cref="ApiSite"/> class.</summary>
    /// <param name="options">The registrations, endpoints and settings of the site.</param>
    /// <exception cref="AggregateException">A registered service depends on one that is not registered.</exception>
    /// <remarks>
    /// The constructor runs the registrations, the pipeline and the mapping. Nothing listens until
    /// <see cref="StartAsync"/>.
    /// </remarks>
    public ApiSite(ApiSiteOptions options)
    {
        _site = new LoopbackSite(new LoopbackSiteOptions
        {
            Environment = options.Environment,
            Settings = options.Settings,
            Register = builder =>
            {
                builder.AddWebDefaults(options.Web ?? (web => web));
                TestSignIn.AddTo(builder.Services);
                builder.Services.AddSingleton<IPersonSignOuts>(_signOuts);
                if (options.Controllers.Count > 0)
                {
                    AddControllers(builder.Services, options.Controllers);
                }

                options.Register?.Invoke(builder);
            },
            Pipeline = app =>
            {
                // The prefix is the API's, as in the service, so its answers carry the API's policy and are not stored.
                var prefix = options.Prefix.Trim('/');
                var pipeline = new WebPipeline { ServesClientFiles = false, ApiPrefix = prefix.Length > 0 ? prefix : null };
                app.UseWebDefaults(options.Pipeline?.Invoke(pipeline) ?? pipeline);
                var api = app.MapGroup(options.Prefix).ValidateRequests();
                options.Map?.Invoke(api);
                if (options.Controllers.Count > 0)
                {
                    api.MapControllers();
                }
            },
        });
    }

    /// <summary>Gets the logs the site writes, from <c>Information</c> up unless the settings say otherwise.</summary>
    public FakeLogCollector Logs => _site.Logs;

    /// <summary>Gets the site's services, as the endpoints see them.</summary>
    public IServiceProvider Services => _site.Services;

    /// <summary>Gets the site's address, such as <c>http://127.0.0.1:52114/</c>.</summary>
    /// <exception cref="InvalidOperationException">The site has not started.</exception>
    public Uri Address => _site.Address;

    /// <summary>Gets a client that sends relative requests to the site, once started, with no one signed in and no cookies.</summary>
    public HttpClient Client => _site.Client;

    /// <summary>Gets the people the endpoints signed out everywhere through <see cref="IPersonSignOuts"/>, in order.</summary>
    /// <remarks>
    /// The site registers <see cref="IPersonSignOuts"/> in place of the sessions a service ends, before
    /// <see cref="ApiSiteOptions.Register"/>. Nothing is recorded here if that registers another, as
    /// <c>AddPostgresSessions</c> does.
    /// </remarks>
    public IReadOnlyList<string> SignedOutEverywhere => _signOuts.People;

    /// <summary>Starts listening on a free loopback port.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public Task StartAsync(CancellationToken cancellationToken) => _site.StartAsync(cancellationToken);

    /// <summary>
    /// Creates a client that sends relative requests to the site and keeps the cookies it sets, so a test can sign in
    /// through a service's own sign-in.
    /// </summary>
    /// <returns>A client that keeps cookies, including Secure ones, as a browser does on <c>localhost</c>, and follows no redirects.</returns>
    /// <exception cref="InvalidOperationException">The site has not started.</exception>
    /// <remarks>The site disposes the client.</remarks>
    public HttpClient ClientKeepingCookies() => _site.ClientKeepingCookies();

    /// <summary>Creates a client that sends relative requests to the site, signed in as the given person.</summary>
    /// <param name="key">The person's <c>NameIdentifier</c> claim, or <see langword="null"/> to omit it.</param>
    /// <param name="name">
    /// The person's <c>Name</c> claim, which need not be ASCII, or <see langword="null"/> to omit it.
    /// </param>
    /// <param name="roles">
    /// The person's <c>Role</c> claims, in addition to any that <c>AddPersonRoles</c> gives them; or <see langword="null"/>.
    /// </param>
    /// <returns>A client signed in as the person.</returns>
    /// <exception cref="ArgumentException">
    /// Neither <paramref name="key"/> nor <paramref name="name"/> is given. Use <see cref="Client"/> for requests from no one.
    /// </exception>
    /// <exception cref="InvalidOperationException">The site has not started.</exception>
    /// <remarks>The site disposes the client.</remarks>
    public HttpClient ClientSignedInAs(string? key = null, string? name = null, IReadOnlyCollection<string>? roles = null) =>
        SignedIn(key, name, roles, []);

    /// <summary>
    /// Creates a client signed in as <see cref="ClientSignedInAs"/> does, with additional claims.
    /// </summary>
    /// <param name="claims">The additional claims, such as an app-specific ID that its endpoints read.</param>
    /// <param name="key">The person's <c>NameIdentifier</c> claim, or <see langword="null"/> to omit it.</param>
    /// <param name="name">The person's <c>Name</c> claim, or <see langword="null"/> to omit it.</param>
    /// <param name="roles">
    /// The person's <c>Role</c> claims, in addition to any that <c>AddPersonRoles</c> gives them; or <see langword="null"/>.
    /// </param>
    /// <returns>A client signed in as the person, with the claims.</returns>
    /// <exception cref="ArgumentException">Neither <paramref name="key"/> nor <paramref name="name"/> is given.</exception>
    /// <exception cref="InvalidOperationException">The site has not started.</exception>
    /// <remarks>The site disposes the client.</remarks>
    public HttpClient ClientSignedInWithClaims(
        IReadOnlyCollection<Claim> claims, string? key = null, string? name = null, IReadOnlyCollection<string>? roles = null) =>
        SignedIn(key, name, roles, claims);

    private HttpClient SignedIn(string? key, string? name, IReadOnlyCollection<string>? roles, IReadOnlyCollection<Claim> claims)
    {
        var client = new HttpClient(new SocketsHttpHandler { UseCookies = false }) { BaseAddress = Address };
        try
        {
            TestSignIn.Name(client.DefaultRequestHeaders, key, name, roles, claims);
        }
        catch (ArgumentException)
        {
            client.Dispose();
            throw;
        }

        lock (_people)
        {
            _people.Add(client);
        }

        return client;
    }

    private static void AddControllers(IServiceCollection services, IReadOnlyList<Type> controllers) =>
        services.AddControllers().ConfigureApplicationPartManager(parts =>
        {
            foreach (var assembly in controllers.Select(controller => controller.Assembly).Distinct())
            {
                if (!parts.ApplicationParts.OfType<AssemblyPart>().Any(part => part.Assembly == assembly))
                {
                    parts.ApplicationParts.Add(new AssemblyPart(assembly));
                }
            }

            parts.FeatureProviders.Add(new HostedControllers(controllers));
        });

    /// <summary>Stops the site, disposes the clients it created, and releases its port.</summary>
    /// <returns>A task that represents the asynchronous dispose operation.</returns>
    public async ValueTask DisposeAsync()
    {
        lock (_people)
        {
            foreach (var client in _people)
            {
                client.Dispose();
            }

            _people.Clear();
        }

        await _site.DisposeAsync();
    }
}
