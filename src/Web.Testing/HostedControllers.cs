using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>Limits the controllers MVC finds to those an <see cref="ApiSite"/> was given, whatever else their assemblies hold.</summary>
internal sealed class HostedControllers : IApplicationFeatureProvider<ControllerFeature>
{
    private readonly IReadOnlyList<Type> _controllers;

    public HostedControllers(IReadOnlyList<Type> controllers)
    {
        _controllers = controllers;
    }

    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        feature.Controllers.Clear();
        foreach (var controller in _controllers)
        {
            feature.Controllers.Add(controller.GetTypeInfo());
        }
    }
}
