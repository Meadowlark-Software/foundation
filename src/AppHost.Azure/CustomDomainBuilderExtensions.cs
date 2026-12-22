using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Azure.AppContainers;
using Azure.Provisioning.AppContainers;

namespace Meadowlark.Foundation.AppHost.Azure;

// Static because extension methods must be.

/// <summary>Provides extension methods that bind a custom domain to a container app.</summary>
public static class CustomDomainBuilderExtensions
{
    /// <summary>
    /// Binds <paramref name="host"/> to the service's container app when it is published to Azure Container Apps, with the
    /// managed certificate <paramref name="certificateName"/> names, or with none while it is <see langword="null"/>.
    /// Otherwise, does nothing.
    /// </summary>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, whose <c>http</c> endpoint is external.</param>
    /// <param name="host">A parameter whose value is the host name, such as <c>orders.example.com</c>.</param>
    /// <param name="certificateName">
    /// A parameter whose value is the name of the environment's managed certificate for <paramref name="host"/>, or
    /// <see langword="null"/> to bind the name without a certificate until that certificate exists.
    /// </param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// A host name takes two deployments, because Azure checks its DNS records when it is bound and issues a managed
    /// certificate only for a name already bound:
    /// </para>
    /// <list type="number">
    /// <item><description>
    /// Add the <c>CNAME</c> record, pointing at the container app's own host name, and the <c>asuid</c> <c>TXT</c> record,
    /// holding the environment's verification ID, then deploy with <paramref name="certificateName"/>
    /// <see langword="null"/>. The name is bound with HTTPS off.
    /// </description></item>
    /// <item><description>
    /// Create the managed certificate, with <c>az containerapp env certificate create</c> or in the portal, then deploy with
    /// <paramref name="certificateName"/> naming it. The name is then served over HTTPS with that certificate.
    /// </description></item>
    /// </list>
    /// <para>
    /// Choose between the two with a setting, not an empty parameter, which <c>aspire deploy</c> refuses. The service
    /// still answers to the host name Azure gives it. <c>WithAzureAllowedHosts</c> allows both names, whichever of the two
    /// methods is called first.
    /// </para>
    /// <para>
    /// The binding is applied alongside any other customization of the container app. A service is published to Container
    /// Apps when it is bound to a Container Apps environment with <c>WithComputeEnvironment</c>, or when that environment
    /// is the app host's only compute environment.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<T> WithCustomDomain<T>(
        this IResourceBuilder<T> service, IResourceBuilder<ParameterResource> host, IResourceBuilder<ParameterResource>? certificateName = null)
        where T : IComputeResource
    {
        var builder = service.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return service;
        }

        service.WithAnnotation(new CustomDomainAnnotation(host.Resource));

        // Decided as the app starts, once the service's environment is known: a Container Apps customization on a service
        // published elsewhere would be misread.
        builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
        {
            if (PublishTarget.EnvironmentOf(service.Resource, started.Model.Resources) is AzureContainerAppEnvironmentResource)
            {
                service.WithAnnotation(new AzureContainerAppCustomizationAnnotation((infrastructure, app) =>
                {
                    if (certificateName is not null)
                    {
                        app.ConfigureCustomDomain(host, certificateName);
                        return;
                    }

                    app.Configuration.Ingress.CustomDomains.Add(new ContainerAppCustomDomain
                    {
                        Name = host.AsProvisioningParameter(infrastructure),
                        BindingType = ContainerAppCustomDomainBindingType.Disabled,
                    });
                }));
            }

            return Task.CompletedTask;
        });
        return service;
    }
}
