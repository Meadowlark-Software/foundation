using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Describes each controller action at the path it answers on, so the OpenAPI document includes the prefix of the route
/// group its controller is mapped on.
/// </summary>
/// <remarks>
/// ASP.NET describes a controller from its route attributes alone, which know nothing of the group <c>MapControllers</c>
/// is called on. A minimal endpoint is described from its endpoint, so it needs no change.
/// </remarks>
internal sealed class ControllerPathDescriptions : IApiDescriptionProvider
{
    private readonly EndpointDataSource _endpoints;

    public ControllerPathDescriptions(EndpointDataSource endpoints)
    {
        _endpoints = endpoints;
    }

    /// <summary>Runs after ASP.NET's own provider for controllers, whose order is -1000.</summary>
    public int Order => -900;

    public void OnProvidersExecuting(ApiDescriptionProviderContext context)
    {
        // An action mapped more than once has one description, which takes the first endpoint's path.
        var patterns = _endpoints.Endpoints.OfType<RouteEndpoint>()
            .Select(endpoint => (Action: endpoint.Metadata.GetMetadata<ControllerActionDescriptor>(), Pattern: endpoint.RoutePattern))
            .Where(mapped => mapped.Action is not null)
            .ToLookup(mapped => mapped.Action?.Id, mapped => mapped.Pattern, StringComparer.Ordinal);

        foreach (var description in context.Results.Where(description => description.ActionDescriptor is ControllerActionDescriptor))
        {
            if (patterns[description.ActionDescriptor.Id].FirstOrDefault() is { } pattern
                && GroupPrefix(pattern, description.ActionDescriptor) is { Length: > 0 } prefix)
            {
                // The OpenAPI document takes its path from the pattern when there is one, and other readers from RelativePath.
                description.RoutePattern = pattern;
                description.RelativePath = string.IsNullOrEmpty(description.RelativePath) ? prefix : $"{prefix}/{description.RelativePath}";
            }
        }
    }

    public void OnProvidersExecuted(ApiDescriptionProviderContext context)
    {
    }

    /// <summary>The segments the endpoint's route has before those of the action's own attributes.</summary>
    /// <remarks>
    /// Empty when a segment holds a parameter, because the description would then name a parameter that it does not list.
    /// </remarks>
    private static string GroupPrefix(RoutePattern pattern, ActionDescriptor action)
    {
        var own = RoutePatternFactory.Parse(action.AttributeRouteInfo?.Template ?? string.Empty).PathSegments.Count;
        var added = pattern.PathSegments.Take(pattern.PathSegments.Count - own).ToList();
        return added.All(segment => segment.Parts.All(part => part is RoutePatternLiteralPart))
            ? string.Join('/', added.Select(segment => string.Concat(segment.Parts.OfType<RoutePatternLiteralPart>().Select(part => part.Content))))
            : string.Empty;
    }
}
