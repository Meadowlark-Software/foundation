using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>Represents the registrations, endpoints and settings of an <see cref="ApiSite"/>.</summary>
public sealed class ApiSiteOptions
{
    /// <summary>
    /// Gets the action that maps the endpoints under test on the group for <see cref="Prefix"/>, as the service's startup
    /// does, such as <c>api =&gt; api.MapNotes()</c>.
    /// </summary>
    /// <remarks>The default is <see langword="null"/>, for a site that hosts only <see cref="Controllers"/>.</remarks>
    public Action<IEndpointRouteBuilder>? Map { get; init; }

    /// <summary>
    /// Gets the controllers the site hosts, mapped under <see cref="Prefix"/> as <c>MapApi().MapControllers()</c> maps
    /// them in the service. The default is empty, which hosts none.
    /// </summary>
    /// <remarks>
    /// Only these controllers are hosted, whatever else their assemblies hold, so one test's controllers do not answer
    /// another's requests. Their routes are under <see cref="Prefix"/>, so a controller routed <c>notes</c> answers
    /// <c>api/notes</c>.
    /// </remarks>
    public IReadOnlyList<Type> Controllers { get; init; } = [];

    /// <summary>
    /// Gets the action that registers the services the endpoints need, such as a substitute for a service they call. It runs
    /// after <c>AddWebDefaults</c> and the test sign-in are registered.
    /// </summary>
    /// <remarks>Do not register another sign-in, such as <c>AddCookieSignIn</c>; it would replace the test's.</remarks>
    public Action<WebApplicationBuilder>? Register { get; init; }

    /// <summary>
    /// Gets the function that changes the web defaults read from <see cref="Settings"/>, as the service's
    /// <c>AddWebDefaults(configure)</c> does, such as
    /// <c>web =&gt; web with { ServiceUnavailableExceptions = [typeof(TimeoutException)] }</c>.
    /// </summary>
    public Func<WebDefaults, WebDefaults>? Web { get; init; }

    /// <summary>
    /// Gets the function that changes the site's pipeline, as the service's <c>UseWebDefaults(pipeline)</c> does, such as
    /// <c>pipeline =&gt; pipeline with { CompressApi = true }</c>.
    /// </summary>
    /// <remarks>The pipeline it receives serves no client files and has <see cref="Prefix"/> as the API's prefix.</remarks>
    public Func<WebPipeline, WebPipeline>? Pipeline { get; init; }

    /// <summary>Gets the path the endpoints are mapped under. The default is <c>api</c>.</summary>
    public string Prefix { get; init; } = "api";

    /// <summary>Gets the host environment's name. The default is <c>Production</c>, so tests see what users see.</summary>
    public string Environment { get; init; } = "Production";

    /// <summary>
    /// Gets the configuration values, keyed by path such as <c>RateLimits:PermitsPerMinute</c>, that override the defaults.
    /// The default is empty.
    /// </summary>
    public IReadOnlyDictionary<string, string?> Settings { get; init; } = new Dictionary<string, string?>();
}
