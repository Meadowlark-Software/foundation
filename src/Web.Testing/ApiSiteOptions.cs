using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>What an <see cref="ApiSite"/> registers, which endpoints it maps, and what it is set up with.</summary>
public sealed class ApiSiteOptions
{
    /// <summary>
    /// Maps the endpoints under test on the group for <see cref="Prefix"/>, as the service's start-up maps them, such as
    /// <c>api =&gt; api.MapNotes()</c>.
    /// </summary>
    public required Action<IEndpointRouteBuilder> Map { get; init; }

    /// <summary>
    /// The services the endpoints need, such as a substitute for the service they call, registered after
    /// <c>AddWebDefaults</c> and the test sign-in. It adds no sign-in of its own, which would replace the test's.
    /// </summary>
    public Action<WebApplicationBuilder>? Register { get; init; }

    /// <summary>
    /// Changes the web defaults read from <see cref="Settings"/>, as the service's <c>AddWebDefaults(configure)</c> does,
    /// such as <c>web =&gt; web with { ServiceUnavailableExceptions = [typeof(TimeoutException)] }</c>.
    /// </summary>
    public Func<WebDefaults, WebDefaults>? Web { get; init; }

    /// <summary>
    /// Changes the pipeline the site runs, which serves no client files and takes <see cref="Prefix"/> as the API's, as
    /// the service's <c>UseWebDefaults(pipeline)</c> does, such as <c>pipeline =&gt; pipeline with { CompressApi = true }</c>.
    /// </summary>
    public Func<WebPipeline, WebPipeline>? Pipeline { get; init; }

    /// <summary>The path the endpoints are mapped under; <c>api</c> unless set, as in the service.</summary>
    public string Prefix { get; init; } = "api";

    /// <summary>The host environment's name; <c>Production</c> unless set, so tests see what people see.</summary>
    public string Environment { get; init; } = "Production";

    /// <summary>Configuration values, keyed by path such as <c>RateLimits:PermitsPerMinute</c>, added over the defaults.</summary>
    public IReadOnlyDictionary<string, string?> Settings { get; init; } = new Dictionary<string, string?>();
}
