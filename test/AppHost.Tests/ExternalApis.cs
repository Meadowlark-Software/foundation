using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Meadowlark.Foundation.AppHost.Tests.Shared;

namespace Meadowlark.Foundation.AppHost.Tests;

// Static because it holds only a helper the probe tests share.
internal static class ExternalApis
{
    // The template's API with external endpoints and health probes. The order in which they are added must not matter.
    public static IResourceBuilder<DotnetProjectResource> Create(IDistributedApplicationBuilder builder, string name, bool externalFirst)
    {
        var api = builder.AddDotnetProject(name, Model.ApiProject);
        return externalFirst ? api.WithExternalHttpEndpoints().WithHealthProbes() : api.WithHealthProbes().WithExternalHttpEndpoints();
    }
}
