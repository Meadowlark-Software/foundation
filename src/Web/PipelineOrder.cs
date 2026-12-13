using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Refuses a pipeline whose steps are registered out of order, or without the services they need, when it is built,
/// instead of letting it run with a limit or a file quietly skipped.
/// </summary>
/// <remarks>
/// It reads the marks ASP.NET leaves in the builder's properties: an explicit <c>UseRouting</c> leaves
/// <see cref="ExplicitRouting"/>, which the routing a <c>WebApplication</c> adds by itself, ahead of every step, does not;
/// <c>UseAuthentication</c> and <c>UseAuthorization</c> leave theirs whether called or added by the application.
/// </remarks>
internal static class PipelineOrder
{
    public const string ExplicitRouting = "__EndpointRouteBuilder";
    public const string Authentication = "__AuthenticationMiddlewareSet";
    public const string Authorization = "__AuthorizationMiddlewareSet";

    /// <summary>Throws unless <c>AddWebDefaults</c> registered what <paramref name="step"/> needs, and records that the app took it.</summary>
    public static void RequireWebDefaults(IApplicationBuilder app, string step)
    {
        if (app.ApplicationServices.GetService<RateLimitSettings>() is null)
        {
            throw new InvalidOperationException(
                $"{step} needs the services builder.AddWebDefaults() registers; call it before builder.Build().");
        }

        Take(app);
    }

    /// <summary>Records that the app took a step, for <see cref="PipelineRequired"/>; nothing without <c>AddWebDefaults</c>.</summary>
    public static void Take(IApplicationBuilder app) => app.ApplicationServices.GetService<PipelineSteps>()?.Take();

    /// <summary>
    /// Throws unless the rate limits go after an explicit <c>UseRouting</c>, so an endpoint's own policy applies, after
    /// <c>UseAuthentication</c> when there is sign-in, so a person is counted as themselves, and before
    /// <c>UseAuthorization</c>, so a request it refuses is counted too.
    /// </summary>
    public static void CheckRateLimits(IApplicationBuilder app)
    {
        const string Order = "Call app.UseRouting(), app.UseAuthentication(), app.UseRateLimits() and app.UseAuthorization() in that order.";
        if (app.Properties.ContainsKey(Authorization))
        {
            throw new InvalidOperationException($"UseRateLimits goes before UseAuthorization, so a refused request is counted too. {Order}");
        }

        var signIn = app.ApplicationServices.GetService<IServiceProviderIsService>()?.IsService(typeof(IAuthenticationSchemeProvider)) is true;
        if (signIn && !app.Properties.ContainsKey(Authentication))
        {
            throw new InvalidOperationException($"UseRateLimits goes after UseAuthentication, so a signed-in person is counted as themselves. {Order}");
        }

        var routedBefore = app.Properties.ContainsKey(ExplicitRouting);
        WhenBuilt(app, () =>
        {
            if (!routedBefore && app.Properties.ContainsKey(ExplicitRouting))
            {
                throw new InvalidOperationException($"UseRateLimits goes after UseRouting, so an endpoint's own rate limit applies. {Order}");
            }
        });
    }

    /// <summary>
    /// Throws unless the client's files are served before an explicit <c>UseRouting</c>: routing first sends a file's
    /// request to the client's pages, which answer it with <c>index.html</c>.
    /// </summary>
    public static void CheckClientFiles(IApplicationBuilder app)
    {
        const string Order = "Call app.UseClientFiles() and then app.UseRouting().";
        if (app.Properties.ContainsKey(ExplicitRouting))
        {
            throw new InvalidOperationException($"UseClientFiles goes before UseRouting, or a file is answered with the client's pages. {Order}");
        }

        WhenBuilt(app, () =>
        {
            if (RoutesByItself(app))
            {
                throw new InvalidOperationException(
                    $"UseClientFiles needs an explicit UseRouting after it: a WebApplication otherwise routes before every step, and a file is answered with the client's pages. {Order}");
            }
        });
    }

    /// <summary>
    /// Throws unless the API's compression goes before an explicit <c>UseRouting</c>, and so before <c>UseOutputCache</c>,
    /// which goes after routing: inside the cache, a kept answer would be kept compressed in the encoding of the request
    /// that filled it, and given to one that accepts another.
    /// </summary>
    public static void CheckApiCompression(IApplicationBuilder app)
    {
        if (app.Properties.ContainsKey(ExplicitRouting))
        {
            throw new InvalidOperationException(
                "UseApiCompression goes before UseRouting, so it is outside the output cache. Call app.UseApiCompression(apiPrefix) after app.UseSecurityHeaders(...) and before app.UseProblemAnswers().");
        }
    }

    /// <summary>Whether a <c>WebApplication</c> will route ahead of every step, because it has endpoints and no explicit <c>UseRouting</c>.</summary>
    private static bool RoutesByItself(IApplicationBuilder app) =>
        !app.Properties.ContainsKey(ExplicitRouting) && app is IEndpointRouteBuilder { DataSources.Count: > 0 };

    /// <summary>Runs <paramref name="check"/> as the pipeline is built, when every step and endpoint has been added.</summary>
    private static void WhenBuilt(IApplicationBuilder app, Action check) =>
        app.Use(next =>
        {
            check();
            return next;
        });
}
