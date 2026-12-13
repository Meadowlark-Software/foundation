using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging.Testing;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// A <see cref="LoopbackSite"/> that runs a service's endpoints behind <c>UseWebDefaults</c>, as the service does, with a
/// test sign-in in place of the session cookie, so a test sends requests as a person without signing them in.
/// </summary>
/// <remarks>
/// It registers <c>AddWebDefaults</c>, a sign-in that believes the person a <see cref="ClientSignedInAs"/> client names,
/// and the fallback policy <c>AddCookieSignIn</c> sets, then <see cref="ApiSiteOptions.Register"/>; it takes
/// <c>UseWebDefaults</c> without the client's files, with <see cref="ApiSiteOptions.Prefix"/> as the API's prefix, then maps the endpoints under <see cref="ApiSiteOptions.Prefix"/>,
/// refusing a request that breaks its type's data annotations as <c>MapApi</c> does. The endpoints are thus tested behind the steps that run before them in the service: the cross-site guard, the
/// security headers, the problem answers and the rate limits. Its clients send no <c>Sec-Fetch-Site</c>, which the guard
/// lets through as it does any caller that is not a browser; a test of a cross-site refusal sets it on its request.
/// </remarks>
public sealed class ApiSite : IAsyncDisposable
{
    private readonly LoopbackSite _site;
    private readonly List<HttpClient> _people = [];
    private readonly RecordedSignOuts _signOuts = new();

    /// <summary>Builds the site, running the registrations, the pipeline and the mapping; nothing listens until <see cref="StartAsync"/>.</summary>
    /// <exception cref="AggregateException">A registered service needs one that is not registered.</exception>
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
                options.Register?.Invoke(builder);
            },
            Pipeline = app =>
            {
                // The prefix is the API's, as in the service, so its answers carry the API's policy and are not stored.
                var prefix = options.Prefix.Trim('/');
                var pipeline = new WebPipeline { ServesClientFiles = false, ApiPrefix = prefix.Length > 0 ? prefix : null };
                app.UseWebDefaults(options.Pipeline?.Invoke(pipeline) ?? pipeline);
                options.Map(app.MapGroup(options.Prefix).ValidateRequests());
            },
        });
    }

    /// <summary>Every log the site writes, at every level from <c>Information</c> up unless the settings say otherwise.</summary>
    public FakeLogCollector Logs => _site.Logs;

    /// <summary>The site's services, as the endpoints see them.</summary>
    public IServiceProvider Services => _site.Services;

    /// <summary>The site's address, such as <c>http://127.0.0.1:52114/</c>.</summary>
    /// <exception cref="InvalidOperationException">The site has not started.</exception>
    public Uri Address => _site.Address;

    /// <summary>A client whose relative requests go to the site from no one signed in, once it has started; it keeps no cookies.</summary>
    public HttpClient Client => _site.Client;

    /// <summary>
    /// The people the endpoints signed out everywhere through <see cref="IPersonSignOuts"/>, in order, which the site
    /// registers in place of the sessions a service ends.
    /// </summary>
    public IReadOnlyList<string> SignedOutEverywhere => _signOuts.People;

    /// <summary>Starts listening on a free loopback port.</summary>
    public Task StartAsync(CancellationToken cancellationToken) => _site.StartAsync(cancellationToken);

    /// <summary>
    /// A client whose relative requests go to the site, keeping the cookies it sets, Secure ones included, as a browser
    /// does on <c>localhost</c>, and following no redirects, so a test signs in through a service's own sign-in. The site
    /// disposes it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The site has not started.</exception>
    public HttpClient ClientKeepingCookies() => _site.ClientKeepingCookies();

    /// <summary>
    /// A client whose relative requests go to the site signed in as the person with <paramref name="key"/> as their
    /// <c>NameIdentifier</c> claim and <paramref name="name"/> as their <c>Name</c>, each left out when not given, and
    /// <paramref name="roles"/> as their <c>Role</c> claims, beside any <c>AddPersonRoles</c> gives them. The site
    /// disposes it.
    /// </summary>
    /// <exception cref="ArgumentException">Neither a key nor a name is given; <see cref="Client"/> sends requests from no one.</exception>
    /// <exception cref="InvalidOperationException">The site has not started.</exception>
    public HttpClient ClientSignedInAs(string? key = null, string? name = null, IReadOnlyCollection<string>? roles = null) =>
        SignedIn(key, name, roles, []);

    /// <summary>
    /// A client signed in as <see cref="ClientSignedInAs"/> says, who also carries <paramref name="claims"/>, such as an
    /// id of the app's own that its endpoints read. The site disposes it.
    /// </summary>
    /// <exception cref="ArgumentException">Neither <paramref name="key"/> nor <paramref name="name"/> is given.</exception>
    /// <exception cref="InvalidOperationException">The site has not started.</exception>
    public HttpClient ClientSignedInWithClaims(
        IReadOnlyCollection<Claim> claims, string? key = null, string? name = null, IReadOnlyCollection<string>? roles = null) =>
        SignedIn(key, name, roles, claims);

    private HttpClient SignedIn(string? key, string? name, IReadOnlyCollection<string>? roles, IReadOnlyCollection<Claim> claims)
    {
        if (string.IsNullOrEmpty(key) && string.IsNullOrEmpty(name))
        {
            throw new ArgumentException($"A person needs a key, a name or both; {nameof(Client)} sends requests from no one.", nameof(key));
        }

        var client = new HttpClient(new SocketsHttpHandler { UseCookies = false }) { BaseAddress = Address };
        if (!string.IsNullOrEmpty(key))
        {
            client.DefaultRequestHeaders.Add(TestSignIn.KeyHeader, Uri.EscapeDataString(key));
        }

        if (!string.IsNullOrEmpty(name))
        {
            client.DefaultRequestHeaders.Add(TestSignIn.NameHeader, Uri.EscapeDataString(name));
        }

        if (roles is { Count: > 0 })
        {
            client.DefaultRequestHeaders.Add(TestSignIn.RolesHeader, string.Join(',', roles.Select(Uri.EscapeDataString)));
        }

        if (claims.Count > 0)
        {
            client.DefaultRequestHeaders.Add(
                TestSignIn.ClaimsHeader,
                string.Join(',', claims.Select(claim => $"{Uri.EscapeDataString(claim.Type)}={Uri.EscapeDataString(claim.Value)}")));
        }

        lock (_people)
        {
            _people.Add(client);
        }

        return client;
    }

    /// <summary>Stops the site, disposes the clients it gave, and lets its port go.</summary>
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
